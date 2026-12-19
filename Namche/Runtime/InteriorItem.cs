using UnityEngine;

[CreateAssetMenu(menuName = "Namche/Interior item")]
public sealed class InteriorItem : ScriptableObject
{
    [SerializeField] private GameObject prefab;
    [SerializeField, Tooltip("Examples include bench, shelf and stove-side.")]
    private string socket = "shelf";
    [SerializeField, Min(.01f)] private float width = .25f;
    [SerializeField, Tooltip("For sacred, personal or quest objects that need manual placement.")]
    private bool manualOnly;
    public GameObject Prefab => prefab;
    public bool Fits(string kind, float span) => !manualOnly && prefab != null && socket == kind && width <= span;
}
