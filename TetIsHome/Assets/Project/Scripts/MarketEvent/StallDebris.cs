using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Do vang ra khi sap hang bi dap (hoa, qua, giay do): khoi nho co vat ly, tu bien mat sau vai giay.
/// Lop Ignore Raycast de khong chan tam danh / tam nhin cua Player va Enemy.
/// </summary>
public static class StallDebris
{
    private static readonly Color[] Colors =
    {
        new Color(0.95f, 0.45f, 0.6f),  // hoa dao
        new Color(1f, 0.82f, 0.15f),    // hoa mai
        new Color(1f, 0.52f, 0.08f),    // quyt
        new Color(0.85f, 0.12f, 0.12f), // giay do
        new Color(0.3f, 0.6f, 0.25f),   // la
    };

    private static Material[] materials;
    private const int MaxAlive = 40;
    private static readonly Queue<GameObject> alive = new Queue<GameObject>();

    public static void Burst(Vector3 at, Vector3 forward, int count)
    {
        EnsureMaterials();
        int layer = LayerMask.NameToLayer("Ignore Raycast");
        for (int i = 0; i < count; i++)
        {
            bool round = Random.value < 0.5f;
            var go = GameObject.CreatePrimitive(round ? PrimitiveType.Sphere : PrimitiveType.Cube);
            go.name = "Do vang (sap bi pha)";
            if (layer >= 0)
                go.layer = layer;
            float size = round ? Random.Range(0.06f, 0.11f) : Random.Range(0.05f, 0.1f);
            go.transform.position = at + Random.insideUnitSphere * 0.25f;
            go.transform.rotation = Random.rotation;
            go.transform.localScale = round ? Vector3.one * size : new Vector3(size * 1.6f, size * 0.25f, size);
            go.GetComponent<Renderer>().sharedMaterial = materials[Random.Range(0, materials.Length)];

            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.05f;
            // Bay ve phia ke dap (nguoc huong nhin vao sap) va len tren
            Vector3 v = -forward * Random.Range(1f, 2.5f) + Vector3.up * Random.Range(2f, 3.5f) +
                        Random.insideUnitSphere * 0.8f;
            body.linearVelocity = v;
            body.angularVelocity = Random.insideUnitSphere * 10f;

            // Qua nhieu thi bo manh cu nhat (manh da tu huy thi la null trong hang doi)
            alive.Enqueue(go);
            while (alive.Count > MaxAlive)
            {
                var old = alive.Dequeue();
                if (old != null)
                    Object.Destroy(old);
            }
            Object.Destroy(go, Random.Range(3f, 4.5f));
        }
    }

    private static void EnsureMaterials()
    {
        if (materials != null)
            return;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        materials = new Material[Colors.Length];
        for (int i = 0; i < Colors.Length; i++)
        {
            var m = new Material(shader) { name = "Do vang " + i };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Colors[i]);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Colors[i]);
            materials[i] = m;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        alive.Clear();
        materials = null;
    }
}
