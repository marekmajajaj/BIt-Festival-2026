using System.Collections.Generic;
using UnityEngine;

// Nawigacja przeciwników po siatce (flow field).
// Liczy raz na starcie odległość każdej komórki od kryształu, omijając przeszkody
// (las, skały – wszystko na warstwach z "Obstacle Layers").
// Przeciwnik w danej komórce idzie do sąsiedniej komórki bliższej kryształowi.
//
// Obszar siatki = prostokąt mapy (Map Bounds) powiększony z każdej strony o Outer Margin.
// Na obwodzie tego prostokąta spawnują się przeciwnicy.
//
// Zaznacz obiekt w edytorze, żeby zobaczyć:
//   fioletowy prostokąt – obszar spawnu/nawigacji
//   czerwone kwadraty   – komórki zablokowane (widoczne po wciśnięciu Play)
//   pomarańczowe        – komórki wolne, ale bez drogi do kryształu
[DefaultExecutionOrder(-100)]
public class FlowField : MonoBehaviour
{
    [Header("Obszar")]
    [Tooltip("Collider obejmujący całą mapę (np. ten sam co w CameraFollow)")]
    [SerializeField] private Collider2D mapBounds;
    [Tooltip("O ile prostokąt spawnu jest większy od mapy z każdej strony")]
    [SerializeField] private float outerMargin = 4f;
    [Tooltip("Używane tylko, gdy Map Bounds jest puste")]
    [SerializeField] private Vector2 manualMapMin = new Vector2(-30f, -20f);
    [SerializeField] private Vector2 manualMapMax = new Vector2(30f, 20f);

    [Header("Siatka")]
    [Tooltip("Rozmiar komórki. Mniejszy = dokładniej, ale wolniej. Najlepiej 1/3 szerokości ścieżki lub mniej.")]
    [SerializeField] private float cellSize = 0.4f;
    [Tooltip("Warstwy przeszkód: las, skały itp. NIE zaznaczaj warstw gracza, przeciwników ani kryształu.")]
    [SerializeField] private LayerMask obstacleLayers;
    [Tooltip("Promień przeciwnika (mniej więcej promień jego collidera)")]
    [SerializeField] private float agentRadius = 0.25f;

    [Header("Cel (jeśli puste – znajdzie się sam)")]
    [SerializeField] private Crystal crystal;

    [Header("Debug")]
    [SerializeField] private bool drawCellsGizmos = true;

    private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };
    private const float Unreached = float.MaxValue;

    private Rect outerRect;
    private int width;
    private int height;
    private bool[] walkable;
    private float[] dist;

    private ContactFilter2D obstacleFilter;
    private readonly Collider2D[] overlapBuffer = new Collider2D[1];
    private readonly RaycastHit2D[] castBuffer = new RaycastHit2D[1];

    public bool IsBuilt { get; private set; }
    public Rect OuterRect => IsBuilt ? outerRect : CalculateOuterRect();
    public float AgentRadius => agentRadius;

    private void Awake()
    {
        SetupFilter();
    }

    private void Start()
    {
        if (crystal == null)
        {
#if UNITY_2023_1_OR_NEWER
            crystal = FindFirstObjectByType<Crystal>();
#else
            crystal = FindObjectOfType<Crystal>();
#endif
        }

        Build();
    }

    private void SetupFilter()
    {
        obstacleFilter = new ContactFilter2D();
        obstacleFilter.SetLayerMask(obstacleLayers);
        obstacleFilter.useTriggers = false;
    }

    // ---------- Budowanie ----------

    // Wywołaj ponownie, jeśli w trakcie gry pojawią się / znikną przeszkody
    [ContextMenu("Przebuduj siatkę")]
    public void Build()
    {
        SetupFilter();
        Physics2D.SyncTransforms();

        if (obstacleLayers.value == 0)
            Debug.LogWarning("FlowField: nie ustawiono Obstacle Layers – przeciwnicy nie będą omijać przeszkód.");

        cellSize = Mathf.Max(0.05f, cellSize);
        outerRect = CalculateOuterRect();
        width = Mathf.Max(1, Mathf.CeilToInt(outerRect.width / cellSize));
        height = Mathf.Max(1, Mathf.CeilToInt(outerRect.height / cellSize));

        int count = width * height;
        if (count > 300000)
            Debug.LogWarning($"FlowField: bardzo dużo komórek ({count}). Zwiększ Cell Size.");

        walkable = new bool[count];
        dist = new float[count];

        // 1. Które komórki są wolne
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = Index(x, y);
                walkable[i] = Physics2D.OverlapCircle(CellCenter(x, y), agentRadius, obstacleFilter, overlapBuffer) == 0;
                dist[i] = Unreached;
            }
        }

        // 2. Komórki docelowe – wokół kryształu
        var heap = new MinHeap();
        SeedTargetCells(heap);

        // 3. Dijkstra – odległość każdej komórki od kryształu
        while (heap.Count > 0)
        {
            int current = heap.Pop(out float d);
            if (d > dist[current]) continue;

            int cx = current % width;
            int cy = current / width;

            for (int n = 0; n < 8; n++)
            {
                int nx = cx + DX[n];
                int ny = cy + DY[n];
                if (!InGrid(nx, ny)) continue;

                int ni = Index(nx, ny);
                if (!walkable[ni]) continue;

                bool diagonal = n >= 4;
                if (diagonal && !CanMoveDiagonal(cx, cy, DX[n], DY[n])) continue;

                float nd = d + (diagonal ? 1.41421f : 1f);
                if (nd < dist[ni])
                {
                    dist[ni] = nd;
                    heap.Push(ni, nd);
                }
            }
        }

        IsBuilt = true;

        // Diagnostyka – od razu widać, czy przeszkody zostały wykryte
        int blocked = 0;
        int unreachable = 0;
        for (int i = 0; i < count; i++)
        {
            if (!walkable[i]) blocked++;
            else if (dist[i] >= Unreached) unreachable++;
        }

        Debug.Log($"FlowField: siatka {width}x{height}, zablokowane komórki: {blocked}, bez drogi do kryształu: {unreachable}.");

        if (blocked == 0)
            Debug.LogWarning("FlowField: NIE wykryto żadnych przeszkód! Sprawdź, czy ściany/las mają warstwę z 'Obstacle Layers' " +
                             "i czy ich collidery NIE są triggerami.");
    }

    private void SeedTargetCells(MinHeap heap)
    {
        Vector2 targetPos;
        Vector2 min;
        Vector2 max;

        if (crystal != null)
        {
            targetPos = crystal.transform.position;
            var col = crystal.GetComponent<Collider2D>();
            if (col != null)
            {
                min = col.bounds.min;
                max = col.bounds.max;
            }
            else
            {
                min = max = targetPos;
            }
        }
        else
        {
            Debug.LogWarning("FlowField: brak kryształu – cel ustawiony na środek mapy.");
            targetPos = outerRect.center;
            min = max = targetPos;
        }

        // Obszar wokół kryształu, z którego przeciwnik może go atakować
        float pad = agentRadius * 2f + cellSize;
        min -= new Vector2(pad, pad);
        max += new Vector2(pad, pad);

        bool seeded = false;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 c = CellCenter(x, y);
                if (c.x < min.x || c.x > max.x || c.y < min.y || c.y > max.y) continue;

                int i = Index(x, y);
                walkable[i] = true;
                dist[i] = 0f;
                heap.Push(i, 0f);
                seeded = true;
            }
        }

        if (!seeded && TryGetCell(targetPos, out int tx, out int ty))
        {
            int i = Index(tx, ty);
            walkable[i] = true;
            dist[i] = 0f;
            heap.Push(i, 0f);
        }
    }

    // ---------- Zapytania ----------

    // Kierunek ruchu dla przeciwnika stojącego w punkcie pos
    public Vector2 GetDirection(Vector2 pos)
    {
        if (!IsBuilt) return Vector2.zero;

        if (!TryGetCell(pos, out int x, out int y))
            return ((Vector2)outerRect.center - pos).normalized; // poza siatką – wróć na siatkę

        int i = Index(x, y);
        float best = walkable[i] ? dist[i] : Unreached;
        int bestX = -1;
        int bestY = -1;

        for (int n = 0; n < 8; n++)
        {
            int nx = x + DX[n];
            int ny = y + DY[n];
            if (!InGrid(nx, ny)) continue;

            int ni = Index(nx, ny);
            if (!walkable[ni] || dist[ni] >= Unreached) continue;
            if (n >= 4 && !CanMoveDiagonal(x, y, DX[n], DY[n])) continue;

            if (dist[ni] < best)
            {
                best = dist[ni];
                bestX = nx;
                bestY = ny;
            }
        }

        if (bestX < 0)
        {
            // Jesteśmy przy krysztale (albo nie ma drogi) – idź prosto do kryształu
            if (crystal != null)
                return ((Vector2)crystal.transform.position - pos).normalized;
            return Vector2.zero;
        }

        Vector2 to = CellCenter(bestX, bestY) - pos;
        return to.sqrMagnitude > 0.000001f ? to.normalized : Vector2.zero;
    }

    // Czy z tego punktu da się dojść do kryształu
    public bool IsReachable(Vector2 pos)
    {
        if (!IsBuilt || !TryGetCell(pos, out int x, out int y)) return false;
        int i = Index(x, y);
        return walkable[i] && dist[i] < Unreached;
    }

    // Czy przeciwnik zmieści się na prostej drodze z "from" do "to" (bez przeszkód)
    public bool HasClearPath(Vector2 from, Vector2 to)
    {
        return HasClearPath(from, to, agentRadius);
    }

    // To samo, ale dla konkretnego promienia (prawdziwy rozmiar przeciwnika)
    public bool HasClearPath(Vector2 from, Vector2 to, float radius)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.001f) return true;

        int hits = Physics2D.CircleCast(from, Mathf.Max(radius, agentRadius), delta / length, obstacleFilter, castBuffer, length);
        return hits == 0;
    }

    // Losowy punkt na obwodzie prostokąta spawnu (odsunięty o inset do środka)
    public Vector2 GetRandomPointOnEdge(float inset)
    {
        Rect r = OuterRect;
        float xMin = r.xMin + inset;
        float xMax = r.xMax - inset;
        float yMin = r.yMin + inset;
        float yMax = r.yMax - inset;

        if (xMax < xMin) xMin = xMax = r.center.x;
        if (yMax < yMin) yMin = yMax = r.center.y;

        float w = xMax - xMin;
        float h = yMax - yMin;
        float perimeter = 2f * (w + h);
        if (perimeter <= 0f) return r.center;

        float t = Random.Range(0f, perimeter);

        if (t < w) return new Vector2(xMin + t, yMin);          // dół
        t -= w;
        if (t < h) return new Vector2(xMax, yMin + t);          // prawo
        t -= h;
        if (t < w) return new Vector2(xMax - t, yMax);          // góra
        t -= w;
        return new Vector2(xMin, yMax - Mathf.Min(t, h));       // lewo
    }

    // ---------- Pomocnicze ----------

    private Rect CalculateOuterRect()
    {
        Vector2 min;
        Vector2 max;

        if (mapBounds != null)
        {
            min = mapBounds.bounds.min;
            max = mapBounds.bounds.max;
        }
        else
        {
            min = manualMapMin;
            max = manualMapMax;
        }

        min -= new Vector2(outerMargin, outerMargin);
        max += new Vector2(outerMargin, outerMargin);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private int Index(int x, int y) => y * width + x;

    private bool InGrid(int x, int y) => x >= 0 && y >= 0 && x < width && y < height;

    private Vector2 CellCenter(int x, int y)
    {
        return new Vector2(outerRect.xMin + (x + 0.5f) * cellSize,
                           outerRect.yMin + (y + 0.5f) * cellSize);
    }

    private bool TryGetCell(Vector2 pos, out int x, out int y)
    {
        x = Mathf.FloorToInt((pos.x - outerRect.xMin) / cellSize);
        y = Mathf.FloorToInt((pos.y - outerRect.yMin) / cellSize);
        return InGrid(x, y);
    }

    // Ruch po skosie tylko, gdy nie ścina rogu przeszkody
    private bool CanMoveDiagonal(int x, int y, int dx, int dy)
    {
        return InGrid(x + dx, y) && InGrid(x, y + dy)
            && walkable[Index(x + dx, y)] && walkable[Index(x, y + dy)];
    }

    private void OnDrawGizmosSelected()
    {
        Rect r = OuterRect;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(new Vector3(r.center.x, r.center.y, 0f), new Vector3(r.width, r.height, 0f));

        if (!drawCellsGizmos || !IsBuilt) return;

        Vector3 size = new Vector3(cellSize * 0.9f, cellSize * 0.9f, 0f);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = Index(x, y);
                if (walkable[i] && dist[i] < Unreached) continue;

                Gizmos.color = walkable[i] ? new Color(1f, 0.5f, 0f, 0.35f) : new Color(1f, 0f, 0f, 0.35f);
                Vector2 c = CellCenter(x, y);
                Gizmos.DrawCube(new Vector3(c.x, c.y, 0f), size);
            }
        }
    }

    // Prosta kolejka priorytetowa (kopiec) do algorytmu Dijkstry
    private class MinHeap
    {
        private readonly List<int> items = new List<int>();
        private readonly List<float> priorities = new List<float>();

        public int Count => items.Count;

        public void Push(int item, float priority)
        {
            items.Add(item);
            priorities.Add(priority);

            int i = items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (priorities[parent] <= priorities[i]) break;
                Swap(i, parent);
                i = parent;
            }
        }

        public int Pop(out float priority)
        {
            int top = items[0];
            priority = priorities[0];

            int last = items.Count - 1;
            items[0] = items[last];
            priorities[0] = priorities[last];
            items.RemoveAt(last);
            priorities.RemoveAt(last);

            int i = 0;
            while (true)
            {
                int left = 2 * i + 1;
                int right = left + 1;
                int smallest = i;

                if (left < items.Count && priorities[left] < priorities[smallest]) smallest = left;
                if (right < items.Count && priorities[right] < priorities[smallest]) smallest = right;
                if (smallest == i) break;

                Swap(i, smallest);
                i = smallest;
            }

            return top;
        }

        private void Swap(int a, int b)
        {
            int tmpItem = items[a];
            items[a] = items[b];
            items[b] = tmpItem;

            float tmpPriority = priorities[a];
            priorities[a] = priorities[b];
            priorities[b] = tmpPriority;
        }
    }
}
