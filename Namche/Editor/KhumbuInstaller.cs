using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Role = NamcheVillager.Role;

public static class KhumbuInstaller
{
    private const string Folder = "Assets/KhumbuService";

    private static T[] InScene<T>() where T : Component =>
        Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None)
          .Where(x => x.gameObject.scene == SceneManager.GetActiveScene()).ToArray();

    private static T Asset<T>(string file, System.Action<T> initialise = null) where T : ScriptableObject
    {
        string path = Folder + "/" + file + ".asset";
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        initialise?.Invoke(asset);
        AssetDatabase.CreateAsset(asset,path);
        return asset;
    }

    private static Transform Marker(Transform parent, string name, Vector3 point, Quaternion rotation)
    {
        GameObject obj = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(obj,"Add " + name);
        Undo.SetTransformParent(obj.transform,parent,"Parent " + name);
        obj.transform.SetPositionAndRotation(point,rotation);
        return obj.transform;
    }

    private static string Key(NamcheVillager v)
    {
        if (v.routine && v.me.voice.seed > 0) return "roster/" + v.me.voice.seed;
        string key = "indoor";
        for (Transform t = v.transform; t != null; t = t.parent)
            key += "/" + t.name + "-" + t.GetSiblingIndex();
        return key;
    }

    [MenuItem("Namche/Khumbu/Install in current scene")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var game = InScene<NamcheGame>().FirstOrDefault();
        var amb = InScene<NamcheAmbience>().FirstOrDefault(a => a.plane != null);
        var gate = game == null ? null : game.places.FirstOrDefault(p => p.name == "Airstrip");
        if (gate == null || amb == null || amb.runwayLength < 240 || game.hud == null)
        {
            Debug.LogError("[Khumbu] Open the built Namche scene with Extra, Airstrip, a HUD and the original plane.");
            return;
        }
        var actors = InScene<NamcheVillager>();
        var keys = new HashSet<string>();
        foreach (var v in actors)
        {
            string key = string.IsNullOrEmpty(v.ResidentId) ? Key(v) : v.ResidentId;
            if (!keys.Add(key)) { Debug.LogError("[Khumbu] Duplicate resident ID " + key + ". Set a unique ID first.",v); return; }
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","KhumbuService");
        var profiles = new Dictionary<Role,ResidentProfile>();
        foreach (Role role in System.Enum.GetValues(typeof(Role)))
            profiles[role] = Asset<ResidentProfile>("Profile-" + role, a => a.SetDefaults(role));
        var route = Asset<DomesticRoute>("ValleyService");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install Khumbu service");
        foreach (var v in actors)
        {
            Undo.RecordObject(v,"Assign resident");
            v.BindResident(Key(v),profiles[v.me.role]);
            PrefabUtility.RecordPrefabInstancePropertyModifications(v);
            EditorUtility.SetDirty(v);
        }
        if (InScene<KhumbuFlight>().Length == 0)
        {
            Transform axis = Marker(amb.transform,"Khumbu runway",amb.runwayCentre,Quaternion.Euler(0,amb.runwayHeading,0));
            Transform stand = Marker(axis,"Parking",amb.plane.position,amb.plane.rotation);
            Transform desk = Marker(axis,"Passenger gate",gate.at,Quaternion.Euler(0,gate.heading,0));
            var strip = Undo.AddComponent<MountainStrip>(axis.gameObject);
            strip.Configure(amb.runwayLength,amb.runwayGrade,stand,desk);
            var service = Undo.AddComponent<KhumbuFlight>(amb.gameObject);
            var crew = actors.Where(v => v.me.role == Role.Pilot && (v.transform.position-gate.at).sqrMagnitude < 10000).ToArray();
            foreach (var member in crew)
            {
                Undo.RecordObject(member,"Keep crew on apron");
                member.workRadius = Mathf.Min(5,member.workRadius);
                PrefabUtility.RecordPrefabInstancePropertyModifications(member);
            }
            service.Configure(amb,route,strip,crew);
            if (crew.Length == 0) Debug.LogWarning("[Khumbu] No crew found. Dispatch uses the unattended fallback.");
            EditorUtility.SetDirty(service);
            EditorUtility.SetDirty(strip);
        }
        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[Khumbu] Bound " + actors.Length + " residents. Check clearance, then save this scene.");
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new System.InvalidOperationException("[Khumbu] " + message);
    }

    [MenuItem("Namche/Khumbu/Check service")]
    public static void Check()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var actors = InScene<NamcheVillager>();
        Require(actors.Length > 0 && actors.All(v => !string.IsNullOrEmpty(v.ResidentId)), "Missing residents or IDs.");
        Require(actors.Select(v => v.ResidentId).Distinct().Count() == actors.Length, "Duplicate resident IDs.");
        Require(InScene<KhumbuFlight>().Length == 1,"Expected a single flight controller.");
        var strips = InScene<MountainStrip>();
        Require(strips.Length > 0, "Missing runway.");
        var defaults = ScriptableObject.CreateInstance<DomesticRoute>();
        try
        {
            Require(defaults.Slot(0,6) == -1 && defaults.Slot(0,7) == 420 && defaults.Slot(0,9) == -1, "Slot bounds.");
            Require(defaults.Slot(1,7) == 1860 && defaults.Slot(0,15.99f) == -1,"Next day or expired slot.");
            Require(defaults.Permits(8,0,0,9) && !defaults.Permits(8,0,0,-11) &&
                !defaults.Permits(8,.8f,0,0) && !defaults.Permits(8,0,.6f,0) && !defaults.Permits(17,0,0,0),"Weather gate.");
            Require(NamcheVillager.IdentitySeed("roster/1") != NamcheVillager.IdentitySeed("roster/2"),"Identity collision.");
        }
        finally { Object.DestroyImmediate(defaults); }
        Physics.SyncTransforms();
        int hazards = 0;
        foreach (var s in strips)
        {
            Require(s.Ready && !s.Occupied(s.Gate) && !s.Occupied(s.Stand.position), "Gate or parking stand invalid.");
            Require(Vector3.Distance(s.Final(1),s.Point(s.Touch)) < .01f && Vector3.Distance(s.Climb(0),s.Point(s.Lift)) < .01f,"Air/ground join.");
            float previous = 0;
            for (int i = 0; i <= 100; i++)
            {
                float u = i / 100f;
                float distance = MountainStrip.Rollout(u);
                Require(distance >= previous && distance <= 1,"Rollout reversal.");
                previous = distance;
                if (i == 0 || i == 100) continue;
                foreach (Vector3 p in new[] { s.Climb(u), s.Final(u) })
                {
                    if (Physics.CheckSphere(p + Vector3.up * 2f,1.5f,NamchePlayer.SolidMask,QueryTriggerInteraction.Ignore)
                        || (Physics.Raycast(p + Vector3.up * 1200f,Vector3.down,out RaycastHit hit,1500f,NamchePlayer.SolidMask,QueryTriggerInteraction.Ignore)
                        && hit.point.y > p.y + .3f))
                    {
                        if (++hazards <= 5) Debug.LogWarning("[Khumbu] Inspect flight path near " + p,s);
                    }
                }
            }
            Require(previous == 1 && MountainStrip.Rollout(0) == 0,"Rollout endpoints.");
        }
        Debug.Log("[Khumbu] Identity, default schedule, weather and runway math checked. Potential path conflicts: " + hazards);
    }
}
