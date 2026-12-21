using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

/// Test only: with NAMCHE_SHOTS set to a text file, flies the camera through its views, saves a picture of each and quits.
/// A line is: name x y z heading pitch lens hour [player] [punch|jump]. y may be g1.7 for metres above the ground.
[DefaultExecutionOrder(30000)]
public class ShotRunner : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Go()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NAMCHE_SHOTS"))) return;
        NamcheInput.Scripted = true;
        DontDestroyOnLoad(new GameObject("Shots").AddComponent<ShotRunner>().gameObject);
    }

    static float Land(float x, float z)
    {
        RaycastHit h;
        return Physics.Raycast(new Vector3(x, 4000f, z), Vector3.down, out h, 8000f, NamchePlayer.SolidMask) ? h.point.y : 0f;
    }

    Action doing;
    void LateUpdate() { if (doing != null) { Action d = doing; doing = null; d(); } }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        string list = Environment.GetEnvironmentVariable("NAMCHE_SHOTS"), dir = Environment.GetEnvironmentVariable("NAMCHE_OUT");
        int level;
        if (!int.TryParse(Environment.GetEnvironmentVariable("NAMCHE_LEVEL"), out level)) level = 3;
        while (NamcheGame.Main == null || NamcheGame.Main.player == null || NamcheLoading.Active) yield return null;
        for (int i = 0; i < 60; i++) yield return null;
        NamcheGame g = NamcheGame.Main;
        g.automatic = false;
        g.level = (NamcheGame.Level)level;
        g.Apply();
        if (NamcheSky.Main != null) NamcheSky.Main.running = false;
        if (NamcheWeather.Main != null) NamcheWeather.Main.Set(NamcheWeather.Kind.Clear, 0.01f);
        Camera cam = g.player.cam;
        RenderTexture ldr = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        foreach (string line in File.ReadAllLines(list))
        {
            if (line.Trim().Length == 0 || line[0] == '#') continue;
            string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<int, float> F = i => float.Parse(w[i], CultureInfo.InvariantCulture);
            float x = F(1), z = F(3), y = w[2][0] == 'g' ? Land(x, z) + float.Parse(w[2].Substring(1), CultureInfo.InvariantCulture) : F(2);
            if (NamcheSky.Main != null) NamcheSky.Main.hour = F(7);
            bool own = w.Length > 8;                                           // the game's own camera behind the climber
            string act = w.Length > 9 ? w[9] : "";
            g.player.enabled = own;
            if (own) { g.player.Teleport(new Vector3(x, y, z), F(4)); g.player.SetView(F(4), F(5)); }
            float t0 = Time.realtimeSinceStartup;
            int n = 0, frames = act == "" ? 40 : 110, saved = 0;
            while (n < frames || Time.realtimeSinceStartup - t0 < 2.5f)
            {
                n++;
                if (act == "punch" && n > 40) NamcheArms.ScriptFire = n % 6 == 0;
                if (act == "jump") NamcheInput.ScriptJump = n > 45 && n < 60;
                bool keep = act != "" && n > (act == "punch" ? 56 : 46) && n % (act == "punch" ? 5 : 4) == 0 && saved < 10;
                doing = () =>
                {
                    if (act != "")                                         // seen from his left front, not from behind
                    {
                        Transform b = g.player.transform;
                        Vector3 eye = b.position + b.rotation * new Vector3(-2.3f, 1.35f, 1.3f);
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(b.position + Vector3.up * 1.0f + b.forward * 0.25f - eye));
                        cam.fieldOfView = 50f;
                    }
                    if (!own) { cam.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(F(5), F(4), 0)); cam.fieldOfView = F(6); }
                    cam.targetTexture = ldr;
                    cam.Render();
                    cam.targetTexture = null;
                    if (keep) Save(ldr, Path.Combine(dir, w[0] + "_" + saved + ".jpg"));
                };
                yield return null;
                if (keep) saved++;
            }
            NamcheInput.ScriptJump = false;
            Save(ldr, Path.Combine(dir, w[0] + ".jpg"));
            Debug.Log("[Shot] " + w[0] + " at y " + y.ToString("F0") + ", " + ((Time.realtimeSinceStartup - t0) * 1000f / n).ToString("F0") + " ms a frame");
        }
        Debug.Log("[Shot] finished");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    static void Save(RenderTexture rt, string file)
    {
        RenderTexture.active = rt;
        Texture2D p = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        p.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        p.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, p.EncodeToJPG(90));
        Destroy(p);
    }
}
