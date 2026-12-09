using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ban do loi di cua cho (lop duong vang son tren Terrain), nuong san tu Editor
/// (Tools > TetIsHome > NPC > 17). Nguoi di cho dung luc choi de:
/// - chon diem ngau nhien tren duong (RandomPoint)
/// - tim duong A* chi tren duong, uu tien di giua duong (FindPath)
/// - kiem tra mot diem con tren duong khong (IsWalkable) khi ne nguoi khac.
/// O luoi: 0 = ngoai duong, 1 = duong nhung bi vat the chiem (quay, chau...), 2 = duong trong.
/// </summary>
[DisallowMultipleComponent]
public class MarketWalkMap : MonoBehaviour
{
    private const float EdgeCost = 12f;      // gan mep ton hon -> di giua duong
    private const float BlockedCost = 25f;   // o bi chiem: chi di qua khi bat buoc
    private const float AgentRadius = 0.35f;
    private const float KeepCenterRatio = 0.6f;

    [SerializeField, HideInInspector] private Vector3 origin;
    [SerializeField, HideInInspector] private float cell = 0.5f;
    [SerializeField, HideInInspector] private int width;
    [SerializeField, HideInInspector] private int height;
    [SerializeField, HideInInspector] private byte[] cells = new byte[0];

    [Tooltip("Diem dung truoc cac gian hang (truc Z = huong nhin vao gian)")]
    [SerializeField] private List<Transform> stallStops = new List<Transform>();

    private float[] edge; // khoang cach (so o) toi mep duong
    private Terrain terrain;

    public IReadOnlyList<Transform> StallStops => stallStops;
    public int WalkableCount { get; private set; }

    // ------------------------------------------------------------------ du lieu (Editor ghi)

    public void SetGrid(Vector3 gridOrigin, float cellSize, int w, int h, byte[] data)
    {
        origin = gridOrigin;
        cell = cellSize;
        width = w;
        height = h;
        cells = data;
        edge = null;
    }

    public void SetStallStops(IEnumerable<Transform> stops) => stallStops = new List<Transform>(stops);

    private void Awake()
    {
        terrain = Terrain.activeTerrain;
        int n = 0;
        foreach (byte c in cells)
            if (c == 2) n++;
        WalkableCount = n;
    }

    // ------------------------------------------------------------------ truy van

    private int Index(int x, int z) => z * width + x;
    private bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < width && z < height;
    private bool Road(int x, int z) => InBounds(x, z) && cells[Index(x, z)] != 0;
    private bool Free(int x, int z) => InBounds(x, z) && cells[Index(x, z)] == 2;

    private Vector2Int ToCell(Vector3 p) =>
        new Vector2Int(Mathf.FloorToInt((p.x - origin.x) / cell), Mathf.FloorToInt((p.z - origin.z) / cell));

    private Vector3 ToWorld(int x, int z, float fallbackY)
    {
        var p = new Vector3(origin.x + (x + 0.5f) * cell, fallbackY, origin.z + (z + 0.5f) * cell);
        if (terrain != null)
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
        return p;
    }

    /// <summary>Diem nam tren duong trong (khong vao quay / chau / ngoai co).</summary>
    public bool IsWalkable(Vector3 p)
    {
        var c = ToCell(p);
        return Free(c.x, c.y);
    }

    /// <summary>Khoang cach (m) tu diem toi mep duong; 0 neu ngoai duong.</summary>
    public float EdgeDistance(Vector3 p)
    {
        var c = ToCell(p);
        return InBounds(c.x, c.y) ? Edge()[Index(c.x, c.y)] * cell : 0f;
    }

    /// <summary>Diem ngau nhien tren duong trong, cach near tu minDistance toi maxDistance, cach mep it nhat minEdge (m).</summary>
    public bool RandomPoint(Vector3 near, float minDistance, float maxDistance, float minEdge, out Vector3 point)
    {
        var e = Edge();
        float need = minEdge / cell;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(minDistance, maxDistance);
            var c = ToCell(near + new Vector3(offset.x, 0f, offset.y));
            if (!Free(c.x, c.y) || e[Index(c.x, c.y)] < need)
                continue;
            point = ToWorld(c.x, c.y, near.y);
            return true;
        }

        point = near;
        return false;
    }

    // ------------------------------------------------------------------ tim duong

    /// <summary>A* 8 huong tren duong, uu tien giua duong. Tra ve cac diem re (bo diem dau); null neu khong toi duoc.</summary>
    public List<Vector3> FindPath(Vector3 from, Vector3 to)
    {
        if (!NearestRoad(ToCell(from), out var s) || !NearestRoad(ToCell(to), out var t))
            return null;

        var e = Edge();
        EnsureBuffers();
        stamp++; // o nao co stamp cu = chua tham trong lan tim nay (khoi xoa mang moi lan)
        var open = this.open;
        open.Clear();

        int si = Index(s.x, s.y), ti = Index(t.x, t.y);
        Touch(si);
        g[si] = 0f;
        open.Push(si, Heuristic(s, t));

        while (open.Count > 0)
        {
            int ci = open.Pop();
            if (closed[ci] == stamp)
                continue;
            if (ci == ti)
                return Simplify(Reconstruct(came, ci, si), from.y);
            closed[ci] = stamp;

            int cx = ci % width, cz = ci / width;
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0)
                    continue;
                int nx = cx + dx, nz = cz + dz;
                if (!Road(nx, nz))
                    continue;
                int ni = Index(nx, nz);
                if (closed[ni] == stamp)
                    continue;
                Touch(ni);
                if (dx != 0 && dz != 0 && (!Road(cx + dx, cz) || !Road(cx, cz + dz)))
                    continue; // khong lach cheo ra ngoai mep

                float step = dx != 0 && dz != 0 ? 1.4142f : 1f;
                if (!Free(nx, nz))
                    step *= BlockedCost;
                float d = Mathf.Max(1f, e[ni]);
                step *= 1f + EdgeCost / (d * d);
                float cost = g[ci] + step;
                if (cost >= g[ni])
                    continue;
                g[ni] = cost;
                came[ni] = ci;
                open.Push(ni, cost + Heuristic(new Vector2Int(nx, nz), t));
            }
        }

        return null;
    }

    // Bo dem dung lai giua cac lan tim duong (tranh cap phat mang lon moi lan -> giat vi GC)
    private float[] g;
    private int[] came;
    private int[] closed;
    private int[] seen;
    private int stamp;
    private readonly MinHeap open = new MinHeap();

    private void EnsureBuffers()
    {
        int count = width * height;
        if (g != null && g.Length == count)
            return;
        g = new float[count];
        came = new int[count];
        closed = new int[count];
        seen = new int[count];
        stamp = 0;
    }

    /// <summary>Lan dau gap o trong lan tim nay: dat lai g / came.</summary>
    private void Touch(int i)
    {
        if (seen[i] == stamp)
            return;
        seen[i] = stamp;
        g[i] = float.MaxValue;
        came[i] = -1;
    }

    private bool NearestRoad(Vector2Int start, out Vector2Int result)
    {
        for (int r = 0; r <= 8; r++)
        for (int dx = -r; dx <= r; dx++)
        for (int dz = -r; dz <= r; dz++)
        {
            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                continue;
            if (Free(start.x + dx, start.y + dz))
            {
                result = new Vector2Int(start.x + dx, start.y + dz);
                return true;
            }
        }

        result = start;
        return false;
    }

    private static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dz = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dz) + 0.4142f * Mathf.Min(dx, dz);
    }

    private List<Vector2Int> Reconstruct(int[] cameFrom, int i, int start)
    {
        var path = new List<Vector2Int>();
        for (; i >= 0; i = i == start ? -1 : cameFrom[i])
            path.Add(new Vector2Int(i % width, i / width));
        path.Reverse();
        return path;
    }

    /// <summary>Giu diem re: bo diem giua neu nhin thang toi diem sau ma van tren duong, khong sat mep.</summary>
    private List<Vector3> Simplify(List<Vector2Int> path, float y)
    {
        var result = new List<Vector3>();
        int anchor = 0;
        for (int i = 2; i < path.Count; i++)
        {
            if (!ClearLine(path[anchor], path[i]))
            {
                result.Add(ToWorld(path[i - 1].x, path[i - 1].y, y));
                anchor = i - 1;
            }
        }

        if (path.Count > 1)
            result.Add(ToWorld(path[path.Count - 1].x, path[path.Count - 1].y, y));
        else if (path.Count == 1)
            result.Add(ToWorld(path[0].x, path[0].y, y));
        return result;
    }

    private bool ClearLine(Vector2Int a, Vector2Int b)
    {
        var e = Edge();
        float keep = KeepCenterRatio * Mathf.Min(e[Index(a.x, a.y)], e[Index(b.x, b.y)]);
        Vector2 pa = a, pb = b;
        float len = Vector2.Distance(pa, pb);
        int steps = Mathf.CeilToInt(len * 3f);
        Vector2 dir = len > 0.001f ? (pb - pa) / len : Vector2.zero;
        Vector2 side = new Vector2(-dir.y, dir.x) * (AgentRadius / cell);

        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(pa, pb, steps == 0 ? 0f : (float)i / steps);
            int x = Mathf.RoundToInt(p.x), z = Mathf.RoundToInt(p.y);
            if (!Free(x, z) || e[Index(x, z)] < keep)
                return false;
            Vector2 l = p + side, r = p - side;
            if (!Road(Mathf.RoundToInt(l.x), Mathf.RoundToInt(l.y)) || !Road(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y)))
                return false;
        }

        return true;
    }

    /// <summary>Khoang cach (so o, chamfer 1 / 1.414) tu moi o duong toi o ngoai duong gan nhat.</summary>
    private float[] Edge()
    {
        if (edge != null && edge.Length == width * height)
            return edge;

        var d = new float[width * height];
        const float big = 1e6f;
        for (int i = 0; i < d.Length; i++)
            d[i] = cells[i] != 0 ? big : 0f;

        float At(int x, int z) => InBounds(x, z) ? d[Index(x, z)] : 0f;
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            int i = Index(x, z);
            if (d[i] == 0f) continue;
            d[i] = Mathf.Min(d[i], At(x - 1, z) + 1f, At(x, z - 1) + 1f,
                Mathf.Min(At(x - 1, z - 1), At(x + 1, z - 1)) + 1.4142f);
        }
        for (int z = height - 1; z >= 0; z--)
        for (int x = width - 1; x >= 0; x--)
        {
            int i = Index(x, z);
            if (d[i] == 0f) continue;
            d[i] = Mathf.Min(d[i], At(x + 1, z) + 1f, At(x, z + 1) + 1f,
                Mathf.Min(At(x + 1, z + 1), At(x - 1, z + 1)) + 1.4142f);
        }

        edge = d;
        return d;
    }

    /// <summary>Hang doi uu tien nho (f nho nhat ra truoc).</summary>
    private sealed class MinHeap
    {
        private readonly List<(float f, int i)> items = new List<(float f, int i)>();
        public int Count => items.Count;
        public void Clear() => items.Clear();

        public void Push(int index, float f)
        {
            items.Add((f, index));
            int c = items.Count - 1;
            while (c > 0)
            {
                int p = (c - 1) / 2;
                if (items[p].f <= items[c].f) break;
                (items[p], items[c]) = (items[c], items[p]);
                c = p;
            }
        }

        public int Pop()
        {
            int top = items[0].i;
            int last = items.Count - 1;
            items[0] = items[last];
            items.RemoveAt(last);
            int c = 0;
            while (true)
            {
                int l = c * 2 + 1, r = l + 1, m = c;
                if (l < items.Count && items[l].f < items[m].f) m = l;
                if (r < items.Count && items[r].f < items[m].f) m = r;
                if (m == c) break;
                (items[m], items[c]) = (items[c], items[m]);
                c = m;
            }
            return top;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
        foreach (var s in stallStops)
        {
            if (s == null) continue;
            Gizmos.DrawWireSphere(s.position, 0.25f);
            Gizmos.DrawRay(s.position + Vector3.up * 0.1f, s.forward * 0.8f);
        }
    }
}
