using System.Collections.Generic;
using UnityEngine;

// Cac cay lon trong khuon vien DENMAU: noi la roi, chim hot (tren tan) va de keu (duoi goc)
public class AmbienceTrees
{
    // Xen ke: vi tri chan = chim hot, le = de keu -> ca hai deu rai tu san truoc ra san sau
    private static readonly string[] TREE_NAMES =
    {
        "CAYSANTRUOC1", "CAYSANTRUOC2", "cayda", "CAYDA4", "CAYDA1.001", "CAYDA2.001", "cay1", "Empty.003", "cay23", "cay13",
    };

    public List<Bounds> Crowns { get; } = new List<Bounds>();

    public AmbienceTrees(GameObject grounds)
    {
        Transform[] transforms = grounds.GetComponentsInChildren<Transform>(true);
        foreach (string treeName in TREE_NAMES)
        {
            foreach (Transform candidate in transforms)
            {
                if (candidate.name == treeName && TryGetBounds(candidate, out Bounds bounds))
                {
                    Crowns.Add(bounds);
                    break;
                }
            }
        }
    }

    public static bool TryGetBounds(Transform root, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled)
            {
                continue;
            }

            if (found)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            else
            {
                bounds = renderer.bounds;
                found = true;
            }
        }

        return found;
    }
}
