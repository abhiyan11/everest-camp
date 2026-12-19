using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Namche/Domestic route")]
public sealed class DomesticRoute : ScriptableObject
{
    [SerializeField] private string hub = "Kathmandu";
    [SerializeField] private float[] departures = { 7f, 10.5f, 13f };
    [SerializeField, Min(.1f)] private float windowHours = 1.3f;
    [SerializeField, Range(1, 19)] private int seats = 12;
    [SerializeField, Range(0, 300)] private int cargoKg = 50;
    [SerializeField, Min(3)] private float boardingSeconds = 15f;
    [SerializeField, Range(1, 25)] private float maxCrosswind = 10f;
    [SerializeField, Range(0, 1)] private float maxMist = .42f;
    [SerializeField, Range(0, 1)] private float maxFall = .3f;
    [SerializeField, Min(0)] private float transitSeconds = 8f;
    public string Hub => hub;
    public int Seats => seats;
    public int Cargo => cargoKg;
    public float Boarding => Mathf.Max(3, boardingSeconds);
    public float Transit => Mathf.Max(0, transitSeconds);

    public string Timetable()
    {
        return string.Join("  /  ", Array.ConvertAll(departures, h =>
        {
            int minute = Mathf.RoundToInt(h * 60);
            return (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00");
        }));
    }

    // The latest open slot wins after clock acceleration. A slot can only be consumed once.
    public int Slot(int day, float hour)
    {
        int key = -1;
        if (hour < 6.5f || hour >= 16f) return key;
        foreach (float departure in departures)
            if (departure >= 6.5f && departure <= hour && hour - departure < windowHours)
                key = Mathf.Max(key, day * 1440 + Mathf.RoundToInt(departure * 60f));
        return key;
    }

    public bool Permits(float hour, float mist, float fall, float crosswind)
        => hour >= 6.5f && hour < 16f && mist < maxMist && fall < maxFall && Mathf.Abs(crosswind) <= maxCrosswind;
}
