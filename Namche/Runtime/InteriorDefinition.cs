using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Namche/Interior definition")]
public sealed class InteriorDefinition : ScriptableObject
{
    [SerializeField, TextArea] private string story;
    [SerializeField] private InteriorItem[] objects = System.Array.Empty<InteriorItem>();
    public string Story => story;

    public GameObject Select(string socket, float span, System.Random rng, HashSet<GameObject> used)
    {
        GameObject pick = null;
        int count = 0;
        foreach (var candidate in objects)
        {
            if (candidate == null || !candidate.Fits(socket,span) || used.Contains(candidate.Prefab)) continue;
            if (rng.Next(++count) == 0) pick = candidate.Prefab;
        }
        return pick;
    }
}
