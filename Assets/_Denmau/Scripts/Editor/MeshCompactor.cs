using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// Dung mesh moi tu 1 phan tam giac cua mesh goc, bo dinh khong con dung (khong thi bounds van om phan da bo).
// Chep nguyen byte tung dinh: giu dung moi kenh (UV1..3, mau, tangent) va dinh dang nen cua mesh goc
public static class MeshCompactor
{
    private const int UINT16_VERTEX_LIMIT = 65535;

    // submeshIndices[s] = chi so dinh (da cong baseVertex) cua mesh goc cho submesh s.
    // keepEmptySubmeshes = false: bo submesh rong, keptSubmeshes cho biet submesh goc nao con lai (de bo vat lieu tuong ung)
    public static Mesh Build(Mesh source, List<int>[] submeshIndices, bool keepEmptySubmeshes, List<int> keptSubmeshes, string meshName)
    {
        int[] newIndexOfOld = new int[source.vertexCount];
        for (int i = 0; i < newIndexOfOld.Length; i++)
        {
            newIndexOfOld[i] = -1;
        }

        keptSubmeshes.Clear();
        int newVertexCount = 0;
        int indexCount = 0;
        for (int submesh = 0; submesh < submeshIndices.Length; submesh++)
        {
            List<int> indices = submeshIndices[submesh];
            if (indices.Count == 0 && !keepEmptySubmeshes)
            {
                continue;
            }

            keptSubmeshes.Add(submesh);
            indexCount += indices.Count;
            for (int i = 0; i < indices.Count; i++)
            {
                int oldIndex = indices[i];
                if (newIndexOfOld[oldIndex] < 0)
                {
                    newIndexOfOld[oldIndex] = newVertexCount;
                    newVertexCount++;
                }
            }
        }

        int[] oldIndexOfNew = new int[newVertexCount];
        for (int oldIndex = 0; oldIndex < newIndexOfOld.Length; oldIndex++)
        {
            if (newIndexOfOld[oldIndex] >= 0)
            {
                oldIndexOfNew[newIndexOfOld[oldIndex]] = oldIndex;
            }
        }

        Mesh mesh = new Mesh { name = meshName };
        using (Mesh.MeshDataArray readArray = Mesh.AcquireReadOnlyMeshData(source))
        {
            Mesh.MeshData read = readArray[0];
            Mesh.MeshDataArray writeArray = Mesh.AllocateWritableMeshData(1);
            Mesh.MeshData write = writeArray[0];
            write.SetVertexBufferParams(newVertexCount, source.GetVertexAttributes());
            for (int stream = 0; stream < read.vertexBufferCount; stream++)
            {
                int stride = source.GetVertexBufferStride(stream);
                if (stride == 0)
                {
                    continue;
                }

                NativeArray<byte> sourceData = read.GetVertexData<byte>(stream);
                NativeArray<byte> targetData = write.GetVertexData<byte>(stream);
                for (int vertex = 0; vertex < newVertexCount; vertex++)
                {
                    NativeArray<byte>.Copy(sourceData, oldIndexOfNew[vertex] * stride, targetData, vertex * stride, stride);
                }
            }

            bool needsUInt32 = newVertexCount > UINT16_VERTEX_LIMIT;
            write.SetIndexBufferParams(indexCount, needsUInt32 ? IndexFormat.UInt32 : IndexFormat.UInt16);
            if (needsUInt32)
            {
                NativeArray<int> target = write.GetIndexData<int>();
                int position = 0;
                foreach (int submesh in keptSubmeshes)
                {
                    foreach (int oldIndex in submeshIndices[submesh])
                    {
                        target[position] = newIndexOfOld[oldIndex];
                        position++;
                    }
                }
            }
            else
            {
                NativeArray<ushort> target = write.GetIndexData<ushort>();
                int position = 0;
                foreach (int submesh in keptSubmeshes)
                {
                    foreach (int oldIndex in submeshIndices[submesh])
                    {
                        target[position] = (ushort)newIndexOfOld[oldIndex];
                        position++;
                    }
                }
            }

            write.subMeshCount = keptSubmeshes.Count;
            int indexStart = 0;
            for (int i = 0; i < keptSubmeshes.Count; i++)
            {
                int count = submeshIndices[keptSubmeshes[i]].Count;
                write.SetSubMesh(i, new SubMeshDescriptor(indexStart, count));
                indexStart += count;
            }

            Mesh.ApplyAndDisposeWritableMeshData(writeArray, mesh);
        }

        mesh.bindposes = source.bindposes;
        mesh.RecalculateBounds();
        return mesh;
    }
}
