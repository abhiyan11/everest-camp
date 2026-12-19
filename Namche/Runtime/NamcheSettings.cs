using UnityEngine;

/// The player's choices, kept between games.
public static class NamcheSettings
{
    public static float Master = 0.9f, Music = 0.8f, Mouse = 1f;
    public static int Quality = 0;                                   // 0 = automatic, then Low, Medium, High, Ultra
    public static bool ShowFps, Full = true;
    public static int Fps = 60;                                      // the most frames drawn every second
    public static float DayMinutes = 12f;                            // one whole day and night, in real minutes
    public static bool Weather = true;                               // false keeps the sky clear
    static readonly int[] FpsSteps = { 30, 60, 90, 120 };
    public static int NextFps(int d) { return FpsSteps[(Mathf.Max(0, System.Array.IndexOf(FpsSteps, Fps)) + d + FpsSteps.Length) % FpsSteps.Length]; }
    static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Load()
    {
        loaded = true;
        Master = PlayerPrefs.GetFloat("ec_master", 0.9f);
        Music = PlayerPrefs.GetFloat("ec_music", 0.8f);
        Mouse = PlayerPrefs.GetFloat("ec_mouse", 1f);
        Quality = PlayerPrefs.GetInt("ec_quality", 0);
        Fps = PlayerPrefs.GetInt("ec_limit", 60);
        if (System.Array.IndexOf(FpsSteps, Fps) < 0) Fps = 60;
        ShowFps = PlayerPrefs.GetInt("ec_fps", 0) == 1;
        DayMinutes = PlayerPrefs.GetFloat("ec_day", 12f);
        Weather = PlayerPrefs.GetInt("ec_weather", 1) == 1;
        Full = Screen.fullScreen;
        AudioListener.volume = Master;
    }

    public static void Save()
    {
        if (!loaded) return;
        AudioListener.volume = Master;
        PlayerPrefs.SetFloat("ec_master", Master);
        PlayerPrefs.SetFloat("ec_music", Music);
        PlayerPrefs.SetFloat("ec_mouse", Mouse);
        PlayerPrefs.SetInt("ec_quality", Quality);
        PlayerPrefs.SetInt("ec_fps", ShowFps ? 1 : 0);
        PlayerPrefs.SetInt("ec_limit", Fps);
        PlayerPrefs.SetFloat("ec_day", DayMinutes);
        PlayerPrefs.SetInt("ec_weather", Weather ? 1 : 0);
        PlayerPrefs.Save();
    }
}
