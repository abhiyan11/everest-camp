using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Attach to the room that NamcheHouse already toggles, with anchors inside the room.
// Only use visual prefabs. Interactive state belongs to the house.
public sealed class RoomDressing : MonoBehaviour
{
    [Serializable]
    private struct Socket
    {
        [SerializeField] private Transform anchor;
        [SerializeField] private string kind;
        [SerializeField, Min(.01f)] private float span;
        public Transform Anchor => anchor;
        public string Kind => kind;
        public float Span => span;
    }

    [SerializeField] private string roomId;
    [SerializeField] private InteriorDefinition definition;
    [SerializeField] private Socket[] sockets = Array.Empty<Socket>();
    private readonly Dictionary<GameObject,ObjectPool<GameObject>> pools = new Dictionary<GameObject,ObjectPool<GameObject>>();
    private readonly List<(ObjectPool<GameObject> pool, GameObject prop)> live = new List<(ObjectPool<GameObject>, GameObject)>();
    private GameObject[] layout;

    private void Awake()
    {
        if (definition == null || string.IsNullOrEmpty(roomId)) return;
        layout = new GameObject[sockets.Length];
        var used = new HashSet<GameObject>();
        var rng = new System.Random(NamcheVillager.IdentitySeed(roomId));
        for (int i = 0; i < sockets.Length; i++)
        {
            var socket = sockets[i];
            if (socket.Anchor == null || !socket.Anchor.IsChildOf(transform)) continue;
            var prefab = definition.Select(socket.Kind,socket.Span,rng,used);
            if (prefab == null) continue;
            used.Add(prefab);
            layout[i] = prefab;
            pools[prefab] = new ObjectPool<GameObject>(() => Instantiate(prefab,transform),
                actionOnRelease: item => item.SetActive(false),actionOnDestroy: item => Destroy(item),
                defaultCapacity: 1,maxSize: 1);
        }
    }

    private void OnEnable()
    {
        if (layout == null) return;
        for (int i = 0; i < layout.Length; i++)
        {
            if (layout[i] == null) continue;
            var pool = pools[layout[i]];
            var item = pool.Get();
            item.transform.SetParent(sockets[i].Anchor,false);
            item.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            item.SetActive(true);
            live.Add((pool,item));
        }
    }

    private void OnDisable()
    {
        foreach (var entry in live) if (entry.prop != null) entry.pool.Release(entry.prop);
        live.Clear();
    }
}
