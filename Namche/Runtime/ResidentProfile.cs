using System;
using UnityEngine;
using Act = NamcheVillager.Act;
using Role = NamcheVillager.Role;

[CreateAssetMenu(menuName = "Namche/Resident profile")]
public sealed class ResidentProfile : ScriptableObject
{
    [Serializable]
    private struct Shift
    {
        [SerializeField, Range(0, 23.99f)] private float hour;
        [SerializeField] private Act activity;
        public float Hour => hour;
        public Act Activity => activity;
    }

    [SerializeField, Range(.75f,1.25f)] private float speed = 1;
    [SerializeField, Range(.9f,1.1f)] private float stride = 1;
    [SerializeField, Range(.8f,1.2f)] private float speechRate = 1;
    [SerializeField, Range(0,45)] private int flexMinutes = 12;
    [SerializeField, Range(0,1)] private float clothChance = .16f;
    [SerializeField, Tooltip("Empty keeps the existing role timetable. Times use the local game clock.")]
    private Shift[] timetable = Array.Empty<Shift>();
    [SerializeField, TextArea] private string[] workLines = Array.Empty<string>();
    [SerializeField, TextArea] private string[] weatherLines = Array.Empty<string>();
    [SerializeField, Tooltip("Clip names already registered in NamcheSounds, without extensions.")]
    private string[] bootClips = Array.Empty<string>();
    [SerializeField] private string[] fabricClips = { "Cloth_0", "Cloth_1" };

    public float Speed => speed;
    public float Stride => stride;
    public float Rate => speechRate;
    public float Flex => flexMinutes / 60f;
    public float ClothChance => clothChance;
    public string Boot(int n) => Pick(bootClips,n);
    public string Fabric(int n) => Pick(fabricClips,n);
    public string Line(bool wet, int n) => Pick(wet ? weatherLines : workLines,n);
    private static string Pick(string[] list, int n) =>
        list == null || list.Length == 0 ? null : list[(n & int.MaxValue) % list.Length];

    public Act At(float hour, Act fallback)
    {
        float age = 25;
        foreach (Shift entry in timetable)
        {
            if (entry.Activity == Act.Flee || entry.Activity == Act.Idle) continue;
            float delta = Mathf.Repeat(hour - entry.Hour,24);
            if (delta < age) { age = delta; fallback = entry.Activity; }
        }
        return fallback;
    }

    public void SetDefaults(Role role)
    {
        string line;
        switch (role)
        {
            case Role.Porter: stride = .94f; clothChance = .38f; line = "Could you hold that strap while I tie it?"; break;
            case Role.Guide: line = "We’ll meet at the tap before we leave."; break;
            case Role.Monk: line = "The path outside is open. Please keep the doorway clear."; break;
            case Role.Shepherd: line = "I’m counting the herd before we move."; break;
            case Role.Child: stride = .92f; speechRate = 1.06f; line = "We’re meeting after school."; break;
            case Role.Trader: speechRate = 1.06f; line = "I’ve put the smaller bags under the counter."; break;
            case Role.Trekker: clothChance = .32f; line = "I’m drying my gloves before the next climb."; break;
            case Role.LodgeOwner: line = "There’s a dry bench by the stove."; break;
            case Role.Shopkeeper: line = "I’ll check the shelf behind me."; break;
            case Role.Pilot: line = "We’re waiting for a clear view down the valley."; break;
            case Role.Youth: line = "I’ll see you at the square later."; break;
            case Role.Farmer: line = "The tools are by the lower wall."; break;
            case Role.Elder: line = "I like the longer path when it’s quiet."; break;
            default: line = "I’ve got a few errands before lunch."; break;
        }
        workLines = new[] { line };
        weatherLines = new[] { "The stones get slippery in this weather.", "I’ll wait here until it clears." };
    }
}
