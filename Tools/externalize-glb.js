// Doi 1 file .glb (anh nhung trong file) sang .gltf + .bin + anh roi, de Unity nen ASTC va gioi han kich thuoc anh.
// glTFast nap anh nhung bang Texture2D.LoadImage -> RGBA32 khong nen (~1 GB bo nho do hoa cho 2 model cua den).
//
// Giu nguyen ten node / mesh / vat lieu va GUID cua file (.glb.meta doi ten thanh .gltf.meta) de scene khong mat tham chieu.
// Gop anh trung noi dung. Vat lieu BLEND ma anh thuc ra khong trong suot -> OPAQUE, chi co vien cat ro -> MASK.
//
// Chay khi Unity KHONG dang import (tot nhat dong Unity hoac de Unity o nen):
//   node Tools/externalize-glb.js Assets/_Denmau/DENMAU.glb --backup ../Den_mau_ModelBackup
//   them --dry-run de chi xem bao cao.
// Sau do mo Unity, cho import xong, chay Tools > DenMau > Finish Model Optimization.
'use strict';

const fs = require('fs');
const path = require('path');
const zlib = require('zlib');
const crypto = require('crypto');

const TEXTURE_ROOT = 'Textures/Models';
const SUFFIX_NORMAL = '__n';
const SUFFIX_LINEAR = '__l';
const SUFFIX_CLAMP = '__c';
const GL_CLAMP_TO_EDGE = 33071;
const GL_REPEAT = 10497;
const GLB_MAGIC = 0x46546c67;
const CHUNK_BIN = 0x004e4942;
const VIEW_ALIGNMENT = 16;
const NAME_MAX_LENGTH = 40;
// Alpha <= CLEAR la trong han, >= SOLID la dac; giua la mo dan
const ALPHA_CLEAR = 5;
const ALPHA_SOLID = 250;
// Hoa van tach nen (anh AI xoa nen) co vien mem 5-25% anh nhung nen da trong han: cat bang alpha clip duoc, re hon BLEND nhieu tren Quest
const MAX_PARTIAL_SHARE_OF_IMAGE = 0.25;
const MAX_PARTIAL_SHARE_OF_SEE_THROUGH = 0.4;
const MASK_CUTOFF = 0.5;

function main()
{
    const args = process.argv.slice(2);
    const glbPath = args.find(a => !a.startsWith('--') && a.toLowerCase().endsWith('.glb'));
    const dryRun = args.includes('--dry-run');
    const backupIndex = args.indexOf('--backup');
    const backupDir = backupIndex >= 0 ? args[backupIndex + 1] : null;
    if (!glbPath || (!dryRun && !backupDir))
    {
        console.error('Usage: node externalize-glb.js <Model.glb> (--dry-run | --backup <folder outside Assets>)');
        process.exit(1);
    }

    const modelDir = path.dirname(glbPath);
    const modelName = path.basename(glbPath, path.extname(glbPath));
    const { json, bin } = readGlb(fs.readFileSync(glbPath));
    const report = { model: modelName };

    const imageViews = new Set((json.images || []).filter(i => i.bufferView !== undefined).map(i => i.bufferView));
    const textureFolder = `${TEXTURE_ROOT}/${modelName}`;
    const files = externalizeImages(json, bin, textureFolder, report);
    fixTransparency(json, bin, imageViews, report);
    const newBin = repackBuffer(json, bin, imageViews, `${modelName}.bin`, report);

    console.log(JSON.stringify(report, null, 2));
    if (dryRun)
    {
        return;
    }

    writeOutputs({ glbPath, modelDir, modelName, json, newBin, files, textureFolder, backupDir });
}

function readGlb(buffer)
{
    if (buffer.readUInt32LE(0) !== GLB_MAGIC)
    {
        throw new Error('Not a GLB file');
    }

    const jsonLength = buffer.readUInt32LE(12);
    const json = JSON.parse(buffer.subarray(20, 20 + jsonLength).toString('utf8'));
    const binHeader = 20 + jsonLength;
    if (binHeader + 8 > buffer.length || buffer.readUInt32LE(binHeader + 4) !== CHUNK_BIN)
    {
        throw new Error('GLB has no BIN chunk');
    }

    const binLength = buffer.readUInt32LE(binHeader);
    return { json, bin: buffer.subarray(binHeader + 8, binHeader + 8 + binLength) };
}

function getViewBytes(json, bin, viewIndex)
{
    const view = json.bufferViews[viewIndex];
    const start = view.byteOffset || 0;
    return bin.subarray(start, start + view.byteLength);
}

// Cung 1 anh co the dung lam normal (can import NormalMap), du lieu tuyen tinh (khong sRGB) hoac mau -> tach file theo cach dung
function collectTextureKinds(json)
{
    const kinds = new Map();
    const mark = (info, kind) =>
    {
        if (!info || info.index === undefined)
        {
            return;
        }

        const current = kinds.get(info.index);
        const rank = { color: 0, linear: 1, normal: 2 };
        if (current === undefined || rank[kind] > rank[current])
        {
            kinds.set(info.index, kind);
        }
    };

    for (const material of json.materials || [])
    {
        const pbr = material.pbrMetallicRoughness || {};
        mark(pbr.baseColorTexture, 'color');
        mark(pbr.metallicRoughnessTexture, 'linear');
        mark(material.normalTexture, 'normal');
        mark(material.occlusionTexture, 'linear');
        mark(material.emissiveTexture, 'color');
        const specular = (material.extensions || {}).KHR_materials_specular;
        if (specular)
        {
            mark(specular.specularTexture, 'linear');
            mark(specular.specularColorTexture, 'color');
        }
    }

    return kinds;
}

function externalizeImages(json, bin, textureFolder, report)
{
    const kinds = collectTextureKinds(json);
    const samplers = json.samplers || [];
    const oldImages = json.images || [];
    const newImages = [];
    const files = new Map();
    const keyToImage = new Map();
    const hashes = oldImages.map(image => crypto.createHash('md5').update(getViewBytes(json, bin, image.bufferView)).digest('hex'));

    for (const texture of json.textures || [])
    {
        const oldImage = oldImages[texture.source];
        const sampler = texture.sampler !== undefined ? samplers[texture.sampler] : {};
        const clamp = (sampler.wrapS || GL_REPEAT) === GL_CLAMP_TO_EDGE && (sampler.wrapT || GL_REPEAT) === GL_CLAMP_TO_EDGE;
        const kind = kinds.get(json.textures.indexOf(texture)) || 'color';
        const hash = hashes[texture.source];
        const key = `${hash}|${kind}|${clamp}`;
        if (!keyToImage.has(key))
        {
            const isPng = oldImage.mimeType === 'image/png';
            const suffix = (kind === 'normal' ? SUFFIX_NORMAL : kind === 'linear' ? SUFFIX_LINEAR : '') + (clamp ? SUFFIX_CLAMP : '');
            const fileName = `${sanitize(oldImage.name || `image${texture.source}`)}_${hash.slice(0, 8)}${suffix}.${isPng ? 'png' : 'jpg'}`;
            files.set(fileName, getViewBytes(json, bin, oldImage.bufferView));
            keyToImage.set(key, newImages.length);
            newImages.push({ name: oldImage.name, uri: `${textureFolder}/${fileName}` });
        }

        // Giu chi so anh cu de con doc alpha o buoc sau
        texture.__oldSource = texture.source;
        texture.source = keyToImage.get(key);
    }

    report.imagesBefore = oldImages.length;
    report.imageFilesAfter = newImages.length;
    report.imageMegabytes = +([...files.values()].reduce((sum, bytes) => sum + bytes.length, 0) / 1e6).toFixed(1);
    // Anh nhung giu lai de phan tich alpha, gan uri sau khi xong
    json.__oldImages = oldImages;
    json.images = newImages;
    return files;
}

function fixTransparency(json, bin, imageViews, report)
{
    const oldImages = json.__oldImages;
    const alphaCache = new Map();
    const counts = { blendBefore: 0, toOpaque: 0, toMask: 0, keptBlend: 0, unknownImage: 0 };
    for (const material of json.materials || [])
    {
        if (material.alphaMode !== 'BLEND')
        {
            continue;
        }

        counts.blendBefore++;
        const pbr = material.pbrMetallicRoughness || {};
        const factorAlpha = (pbr.baseColorFactor || [1, 1, 1, 1])[3];
        if (factorAlpha < 1)
        {
            counts.keptBlend++;
            continue;
        }

        const decision = decideAlphaMode(json, bin, oldImages, pbr.baseColorTexture, alphaCache);
        if (decision === null)
        {
            counts.unknownImage++;
            counts.keptBlend++;
            continue;
        }

        if (decision === 'OPAQUE')
        {
            delete material.alphaMode;
            delete material.alphaCutoff;
            counts.toOpaque++;
        }
        else if (decision === 'MASK')
        {
            material.alphaMode = 'MASK';
            material.alphaCutoff = MASK_CUTOFF;
            counts.toMask++;
        }
        else
        {
            counts.keptBlend++;
        }
    }

    delete json.__oldImages;
    for (const texture of json.textures || [])
    {
        delete texture.__oldSource;
    }

    report.transparency = counts;
}

function decideAlphaMode(json, bin, oldImages, textureInfo, alphaCache)
{
    if (!textureInfo || textureInfo.index === undefined)
    {
        return 'OPAQUE';
    }

    const source = oldImages[json.textures[textureInfo.index].__oldSource];
    if (!source)
    {
        return null;
    }

    const bytes = getViewBytes(json, bin, source.bufferView);
    const key = crypto.createHash('md5').update(bytes).digest('hex');
    if (!alphaCache.has(key))
    {
        alphaCache.set(key, readAlphaStats(bytes));
    }

    const stats = alphaCache.get(key);
    if (stats === null)
    {
        return null;
    }

    if (stats.noAlpha || stats.clear + stats.partial === 0)
    {
        return 'OPAQUE';
    }

    const seeThrough = stats.clear + stats.partial;
    if (stats.partial <= stats.total * MAX_PARTIAL_SHARE_OF_IMAGE && stats.partial <= seeThrough * MAX_PARTIAL_SHARE_OF_SEE_THROUGH)
    {
        return 'MASK';
    }

    return 'BLEND';
}

// Giai ma PNG toi thieu chi de dem alpha. Tra null khi khong chac (interlace, tRNS khoa mau) -> giu BLEND cho an toan
function readAlphaStats(bytes)
{
    if (bytes[0] !== 0x89)
    {
        return { noAlpha: true };
    }

    let offset = 8;
    let width = 0;
    let height = 0;
    let depth = 0;
    let colorType = 0;
    let interlace = 0;
    let transparency = null;
    const data = [];
    while (offset < bytes.length)
    {
        const length = bytes.readUInt32BE(offset);
        const type = bytes.toString('ascii', offset + 4, offset + 8);
        const chunk = bytes.subarray(offset + 8, offset + 8 + length);
        if (type === 'IHDR')
        {
            width = chunk.readUInt32BE(0);
            height = chunk.readUInt32BE(4);
            depth = chunk[8];
            colorType = chunk[9];
            interlace = chunk[12];
        }
        else if (type === 'tRNS')
        {
            transparency = chunk;
        }
        else if (type === 'IDAT')
        {
            data.push(chunk);
        }
        else if (type === 'IEND')
        {
            break;
        }

        offset += 12 + length;
    }

    const hasAlphaChannel = colorType === 4 || colorType === 6;
    if (!hasAlphaChannel && colorType !== 3)
    {
        return transparency ? null : { noAlpha: true };
    }

    if (colorType === 3 && (!transparency || transparency.every(a => a === 255)))
    {
        return { noAlpha: true };
    }

    if (interlace !== 0)
    {
        return null;
    }

    const channels = { 3: 1, 4: 2, 6: 4 }[colorType];
    const stride = Math.ceil(width * channels * depth / 8);
    const filterStep = Math.max(1, (channels * depth) >> 3);
    const raw = zlib.inflateSync(Buffer.concat(data));
    const pixels = unfilter(raw, stride, height, filterStep);
    const stats = { total: width * height, clear: 0, partial: 0 };
    for (let y = 0; y < height; y++)
    {
        for (let x = 0; x < width; x++)
        {
            const alpha = readAlpha(pixels, y * stride, x, colorType, depth, channels, transparency);
            if (alpha <= ALPHA_CLEAR)
            {
                stats.clear++;
            }
            else if (alpha < ALPHA_SOLID)
            {
                stats.partial++;
            }
        }
    }

    return stats;
}

function unfilter(raw, stride, height, step)
{
    const out = Buffer.alloc(stride * height);
    let previous = Buffer.alloc(stride);
    for (let y = 0; y < height; y++)
    {
        const filter = raw[y * (stride + 1)];
        const line = raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1));
        const current = out.subarray(y * stride, (y + 1) * stride);
        for (let x = 0; x < stride; x++)
        {
            const left = x >= step ? current[x - step] : 0;
            const up = previous[x];
            const upLeft = x >= step ? previous[x - step] : 0;
            let value = line[x];
            if (filter === 1)
            {
                value += left;
            }
            else if (filter === 2)
            {
                value += up;
            }
            else if (filter === 3)
            {
                value += (left + up) >> 1;
            }
            else if (filter === 4)
            {
                const estimate = left + up - upLeft;
                const toLeft = Math.abs(estimate - left);
                const toUp = Math.abs(estimate - up);
                const toUpLeft = Math.abs(estimate - upLeft);
                value += toLeft <= toUp && toLeft <= toUpLeft ? left : toUp <= toUpLeft ? up : upLeft;
            }

            current[x] = value & 255;
        }

        previous = current;
    }

    return out;
}

function readAlpha(pixels, rowStart, x, colorType, depth, channels, transparency)
{
    if (colorType === 3)
    {
        const bit = x * depth;
        const packed = pixels[rowStart + (bit >> 3)];
        const index = depth === 8 ? packed : (packed >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);
        return index < transparency.length ? transparency[index] : 255;
    }

    // 16 bit: byte cao dung truoc, du de phan loai
    const bytesPerSample = depth >> 3;
    return pixels[rowStart + x * channels * bytesPerSample + (channels - 1) * bytesPerSample];
}

// Bo cac view chua anh, xep lai cac view con lai; giu do lech theo boi 16 de accessor van dung can le
function repackBuffer(json, bin, imageViews, binUri, report)
{
    const viewMap = new Map();
    const views = [];
    const parts = [];
    let cursor = 0;
    json.bufferViews.forEach((view, index) =>
    {
        if (imageViews.has(index))
        {
            return;
        }

        const oldOffset = view.byteOffset || 0;
        let newOffset = Math.ceil(cursor / VIEW_ALIGNMENT) * VIEW_ALIGNMENT + (oldOffset % VIEW_ALIGNMENT);
        if (newOffset < cursor)
        {
            newOffset += VIEW_ALIGNMENT;
        }

        if (newOffset > cursor)
        {
            parts.push(Buffer.alloc(newOffset - cursor));
        }

        parts.push(bin.subarray(oldOffset, oldOffset + view.byteLength));
        cursor = newOffset + view.byteLength;
        viewMap.set(index, views.length);
        views.push({ ...view, byteOffset: newOffset });
    });

    for (const accessor of json.accessors || [])
    {
        if (accessor.bufferView !== undefined)
        {
            accessor.bufferView = viewMap.get(accessor.bufferView);
        }

        if (accessor.sparse)
        {
            accessor.sparse.indices.bufferView = viewMap.get(accessor.sparse.indices.bufferView);
            accessor.sparse.values.bufferView = viewMap.get(accessor.sparse.values.bufferView);
        }
    }

    json.bufferViews = views;
    const newBin = Buffer.concat(parts);
    json.buffers = [{ byteLength: newBin.length, uri: binUri }];
    report.binMegabytes = +(newBin.length / 1e6).toFixed(1);
    return newBin;
}

function sanitize(name)
{
    const plain = name.replace(/\.(png|jpe?g)$/i, '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D');
    const safe = plain.replace(/[^A-Za-z0-9-]+/g, '_').replace(/^_+|_+$/g, '');
    return (safe || 'image').slice(0, NAME_MAX_LENGTH);
}

// Ghi het file moi truoc, roi moi doi ten .meta va dua .glb ra ngoai: Unity thay "doi duoi" trong 1 lan refresh, GUID giu nguyen
function writeOutputs({ glbPath, modelDir, modelName, json, newBin, files, textureFolder, backupDir })
{
    const textureDir = path.join(modelDir, textureFolder);
    fs.mkdirSync(textureDir, { recursive: true });
    for (const [fileName, bytes] of files)
    {
        fs.writeFileSync(path.join(textureDir, fileName), bytes);
    }

    fs.writeFileSync(path.join(modelDir, `${modelName}.bin`), newBin);
    const gltfPath = path.join(modelDir, `${modelName}.gltf`);
    // Ghi tam ngoai Assets (Unity se import moi file la trong Assets), cung o dia de doi ten la tuc thi
    fs.mkdirSync(backupDir, { recursive: true });
    const staged = path.join(backupDir, `${modelName}.gltf.staged`);
    fs.writeFileSync(staged, JSON.stringify(json));

    fs.renameSync(glbPath, path.join(backupDir, path.basename(glbPath)));
    fs.copyFileSync(`${glbPath}.meta`, path.join(backupDir, `${path.basename(glbPath)}.meta`));
    fs.renameSync(`${glbPath}.meta`, `${gltfPath}.meta`);
    fs.renameSync(staged, gltfPath);
    console.log(`Wrote ${files.size} images, ${gltfPath}. Original moved to ${backupDir}.`);
}

main();
