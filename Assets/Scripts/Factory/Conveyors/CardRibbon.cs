using System.Collections.Generic;
using UnityEngine;

// The look of a conveyor line: a strip of painted grass on the floor, and playing cards that bend up out of a slot in the floor at the start of the line, go
// flat and carry the boxes along (through bends too), then bend back down into a slot at the end. They move at the
// line's speed, stop when it stops, keep a small gap between them and bob gently up and down (ConveyorSystem.Wobble,
// which the boxes riding on them follow too).
//
// The path of a card, by distance s along it: straight up from under the floor to the start slot (s < 0), a quarter
// circle up to belt height, flat along the line, a quarter circle down into the end slot, then straight down. Under
// the floor a card wraps round to the start again, so the same cards keep going round. Each card is a strip mesh
// that is bent along that path every frame (in the line's local space, so moving the line moves its cards).
[RequireComponent(typeof(ConveyorLine))]
public class CardRibbon : MonoBehaviour
{
    private const float Step = 0.05f;   // spacing of the samples along the flat path
    private const int Segments = 30;    // a card's mesh is this many strips along its length

    private class Card
    {
        public Mesh mesh;
        public MeshRenderer renderer;
        public Vector3[] vertices;
        public Vector3[] normals;
    }

    private ConveyorLine line;
    private int signature;

    // The flat path along the middle of the line at floor height, in local space, a sample every Step metres
    private readonly List<Vector3> centre = new List<Vector3>();
    private readonly List<Vector3> forward = new List<Vector3>();
    private float flatLength;
    private float radius;       // of the bends in and out of the floor (= the height the cards ride at)
    private float cardWidth, cardLength, pitch;
    private float lead;         // underground part before the start slot (one card length)
    private float loop;         // full loop (a whole number of card pitches)
    private float travelled;

    private readonly List<Card> cards = new List<Card>();
    private readonly List<GameObject> extras = new List<GameObject>();   // slots, their sparkles, the grass strip
    private Mesh grassMesh;

    void Awake() => line = GetComponent<ConveyorLine>();

    void LateUpdate()
    {
        if (line == null || line.Tiles.Count == 0 || ConveyorSystem.Instance == null) return;
        int now = Signature();
        if (now != signature) { signature = now; Rebuild(); }
        if (cards.Count == 0) return;

        travelled = Mathf.Repeat(travelled + line.Speed * Time.deltaTime, loop);
        for (int i = 0; i < cards.Count; i++)
        {
            float s = Mathf.Repeat(travelled + i * pitch, loop) - lead;
            Bend(cards[i], s);
        }
    }

    // Changes whenever the line's tiles change (joined, turned, moved)
    private int Signature()
    {
        unchecked
        {
            int h = line.Tiles.Count;
            foreach (ConveyorTile t in line.Tiles)
            {
                if (t == null) continue;
                h = h * 31 + t.Cell.x * 73856093;
                h = h * 31 + t.Cell.y * 19349663;
                h = h * 31 + (int)t.InSide * 7 + (int)t.OutSide * 131;
            }
            h = h * 31 + (StartConnected() ? 1 : 0) + (EndConnected() ? 2 : 0);
            return h;
        }
    }

    // ---------- Building ----------

    private void Rebuild()
    {
        ConveyorSystem sys = ConveyorSystem.Instance;
        radius = Mathf.Max(0.05f, sys.BeltHeight - 0.02f);   // just under the boxes
        cardWidth = sys.CardWidth;
        cardLength = sys.CardLength;
        pitch = cardLength + sys.CardGap;

        BuildCentre();
        float visible = Mathf.PI * radius + (flatLength - 2f * radius);
        lead = cardLength;
        int count = Mathf.Max(1, Mathf.CeilToInt((lead + visible) / pitch));
        loop = count * pitch;   // the rest is spare length under the floor at the end

        while (cards.Count > count) { DestroyCard(cards[cards.Count - 1]); cards.RemoveAt(cards.Count - 1); }
        while (cards.Count < count) cards.Add(MakeCard());

        foreach (GameObject g in extras) if (g != null) Destroy(g);
        extras.Clear();
        MakeSlot(0f);
        MakeSlot(flatLength);
        MakeGrass();
    }

    // Is there a belt right before the start / after the end (then the grass runs on into it instead of tapering)?
    private bool StartConnected()
    {
        ConveyorTile first = line.Tiles[0];
        return first != null && FactoryGrid.Instance.GetOccupant(first.Cell + first.InSide.Offset()) is ConveyorTile;
    }

    private bool EndConnected()
    {
        ConveyorTile last = line.Tiles[line.Tiles.Count - 1];
        return last != null && FactoryGrid.Instance.GetOccupant(last.Cell + last.OutSide.Offset()) is ConveyorTile;
    }

    // A strip of painted grass along the line on the floor. Free ends taper off; ends that meet another belt don't,
    // so the grass of connected lines runs on.
    private void MakeGrass()
    {
        ConveyorSystem sys = ConveyorSystem.Instance;
        if (sys.GrassStripMaterial == null) return;
        const int every = 4;   // a row every 4 samples (0.2 m)
        const float taper = 1.2f, repeat = 5f;
        bool startOpen = !StartConnected(), endOpen = !EndConnected();
        float halfWidth = Mathf.Min(sys.GrassStripWidth * 0.5f, FactoryGrid.Instance.CellSize * 0.5f - 0.03f);

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; ; i += every)
        {
            int k = Mathf.Min(i, centre.Count - 1);
            float x = k * Step;
            float w = halfWidth;
            if (startOpen) w *= Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, x / taper));
            if (endOpen) w *= Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, (flatLength - x) / taper));
            Vector3 side = Vector3.Cross(Vector3.up, forward[k]).normalized;
            Vector3 p = centre[k] + Vector3.up * 0.006f;
            // (a tapered end squeezes the texture, so its faded sides come in and round the end off)
            verts.Add(p - side * w);
            verts.Add(p + side * w);
            uvs.Add(new Vector2(0f, x / repeat));
            uvs.Add(new Vector2(1f, x / repeat));
            int row = verts.Count / 2 - 1;
            if (row > 0)
            {
                int a = (row - 1) * 2;
                tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            if (k == centre.Count - 1) break;
        }

        if (grassMesh == null) grassMesh = new Mesh { name = "Grass Strip" };
        grassMesh.Clear();
        grassMesh.SetVertices(verts);
        grassMesh.SetUVs(0, uvs);
        grassMesh.SetTriangles(tris, 0);
        grassMesh.RecalculateNormals();
        grassMesh.RecalculateBounds();

        var go = new GameObject("Grass Strip");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = grassMesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = sys.GrassStripMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.AddComponent<NoHighlight>();
        extras.Add(go);
    }

    // The middle of the line at floor height: straight through straight tiles, a quarter circle through bends
    private void BuildCentre()
    {
        FactoryGrid grid = FactoryGrid.Instance;
        float half = grid.CellSize * 0.5f;
        var raw = new List<Vector3>();
        foreach (ConveyorTile t in line.Tiles)
        {
            Vector3 c = grid.CellCenter(t.Cell);
            Vector3 a = c + t.InSide.ToVector3() * half;
            Vector3 b = c + t.OutSide.ToVector3() * half;
            if (t.IsStraight)
            {
                for (int k = 0; k <= 20; k++) raw.Add(Vector3.Lerp(a, b, k / 20f));
            }
            else
            {
                // Round the corner of the cell where the two sides meet
                Vector3 corner = c + (t.InSide.ToVector3() + t.OutSide.ToVector3()) * half;
                Vector3 ra = a - corner, rb = b - corner;
                for (int k = 0; k <= 20; k++) raw.Add(corner + Vector3.Slerp(ra, rb, k / 20f));
            }
        }
        for (int i = 0; i < raw.Count; i++) raw[i] = transform.InverseTransformPoint(new Vector3(raw[i].x, 0f, raw[i].z));

        // Even spacing by distance
        centre.Clear();
        forward.Clear();
        centre.Add(raw[0]);
        float carried = 0f;
        for (int i = 1; i < raw.Count; i++)
        {
            Vector3 p = raw[i - 1], q = raw[i];
            float d = Vector3.Distance(p, q);
            if (d < 1e-5f) continue;
            float along = Step - carried;
            while (along <= d)
            {
                centre.Add(Vector3.Lerp(p, q, along / d));
                along += Step;
            }
            carried = d - (along - Step);
        }
        if ((centre[centre.Count - 1] - raw[raw.Count - 1]).sqrMagnitude > 1e-6f) centre.Add(raw[raw.Count - 1]);
        flatLength = (centre.Count - 1) * Step;

        for (int i = 0; i < centre.Count; i++)
        {
            Vector3 d = centre[Mathf.Min(i + 1, centre.Count - 1)] - centre[Mathf.Max(i - 1, 0)];
            d.y = 0f;
            forward.Add(d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward);
        }
    }

    private Card MakeCard()
    {
        ConveyorSystem sys = ConveyorSystem.Instance;
        var go = new GameObject("Card");
        go.transform.SetParent(transform, false);
        go.layer = gameObject.layer;
        var card = new Card { mesh = new Mesh { name = "Card" } };
        card.mesh.MarkDynamic();

        int row = Segments + 1;
        card.vertices = new Vector3[row * 4];   // front (2 per row), then back (2 per row)
        card.normals = new Vector3[row * 4];
        var uv = new Vector2[row * 4];
        Rect face = sys.RandomCardFace();
        for (int i = 0; i < row; i++)
        {
            float v = i / (float)Segments;
            uv[i * 2] = new Vector2(face.xMin, Mathf.Lerp(face.yMin, face.yMax, v));
            uv[i * 2 + 1] = new Vector2(face.xMax, Mathf.Lerp(face.yMin, face.yMax, v));
            uv[row * 2 + i * 2] = new Vector2(1f, v);   // back, mirrored so it reads the right way from below
            uv[row * 2 + i * 2 + 1] = new Vector2(0f, v);
        }
        var front = new int[Segments * 6];
        var back = new int[Segments * 6];
        for (int i = 0; i < Segments; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            front[i * 6] = a; front[i * 6 + 1] = c; front[i * 6 + 2] = b;
            front[i * 6 + 3] = b; front[i * 6 + 4] = c; front[i * 6 + 5] = d;
            int o = row * 2;
            back[i * 6] = o + a; back[i * 6 + 1] = o + b; back[i * 6 + 2] = o + c;
            back[i * 6 + 3] = o + b; back[i * 6 + 4] = o + d; back[i * 6 + 5] = o + c;
        }
        card.mesh.vertices = card.vertices;
        card.mesh.uv = uv;
        card.mesh.subMeshCount = 2;
        card.mesh.SetTriangles(front, 0);
        card.mesh.SetTriangles(back, 1);

        go.AddComponent<MeshFilter>().sharedMesh = card.mesh;
        card.renderer = go.AddComponent<MeshRenderer>();
        card.renderer.sharedMaterials = new[] { sys.CardFaceMaterial, sys.CardBackMaterial };
        return card;
    }

    private void DestroyCard(Card card)
    {
        if (card.renderer != null) Destroy(card.renderer.gameObject);
        if (card.mesh != null) Destroy(card.mesh);
    }

    // A dark slit in the floor where the cards come out or go in, with a little shimmer
    private void MakeSlot(float x)
    {
        Flat(x, out Vector3 p, out Vector3 f);
        var slot = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slot.name = "Card Slot";
        Destroy(slot.GetComponent<Collider>());
        slot.transform.SetParent(transform, false);
        slot.transform.localPosition = p + Vector3.up * 0.015f;   // above the grass
        slot.transform.localRotation = Quaternion.LookRotation(f, Vector3.up);
        slot.transform.localScale = new Vector3(cardWidth + 0.15f, 0.01f, 0.12f);
        Material dark = ConveyorSystem.Instance.SlotMaterial;
        if (dark != null) slot.GetComponent<Renderer>().sharedMaterial = dark;
        slot.layer = gameObject.layer;
        extras.Add(slot);

        ParticleSystem shimmer = MagicFx.Shimmer(transform, p + Vector3.up * 0.1f, 2.5f, 0.35f);
        if (shimmer != null) extras.Add(shimmer.gameObject);
    }

    // ---------- Bending ----------

    // Point and direction on the flat path at distance x (floor height)
    private void Flat(float x, out Vector3 point, out Vector3 dir)
    {
        float f = Mathf.Clamp(x, 0f, flatLength) / Step;
        int i = Mathf.Min((int)f, centre.Count - 2);
        if (i < 0) { point = centre[0]; dir = forward[0]; return; }
        float t = f - i;
        point = Vector3.LerpUnclamped(centre[i], centre[i + 1], t);
        dir = Vector3.Slerp(forward[i], forward[i + 1], t);
    }

    // Point on a card's path at distance s, with its direction and the sideways direction
    private Vector3 PathPoint(float s, out Vector3 tangent, out Vector3 side)
    {
        float r = radius;
        float arc = Mathf.PI * 0.5f * r;
        float flatEnd = arc + (flatLength - 2f * r);
        float x, y, tf, tu;   // distance along the flat path, height, and the direction as (along, up)

        if (s < 0f) { x = 0f; y = s; tf = 0f; tu = 1f; }
        else if (s < arc) { float a = s / r; x = r * (1f - Mathf.Cos(a)); y = r * Mathf.Sin(a); tf = Mathf.Sin(a); tu = Mathf.Cos(a); }
        else if (s < flatEnd) { x = r + (s - arc); y = r; tf = 1f; tu = 0f; }
        else if (s < flatEnd + arc) { float a = (s - flatEnd) / r; x = flatLength - r + r * Mathf.Sin(a); y = r * Mathf.Cos(a); tf = Mathf.Cos(a); tu = -Mathf.Sin(a); }
        else { x = flatLength; y = -(s - flatEnd - arc); tf = 0f; tu = -1f; }

        Flat(x, out Vector3 p, out Vector3 f);
        side = Vector3.Cross(Vector3.up, f).normalized;
        tangent = f * tf + Vector3.up * tu;
        return p + Vector3.up * y;
    }

    private void Bend(Card card, float s)
    {
        float r = radius;
        float visibleEnd = Mathf.PI * r + (flatLength - 2f * r);
        bool hidden = s + cardLength <= 0f || s >= visibleEnd;   // all of it is under the floor
        card.renderer.enabled = !hidden;
        if (hidden) return;

        int row = Segments + 1;
        float halfWidth = cardWidth * 0.5f;
        for (int i = 0; i < row; i++)
        {
            Vector3 p = PathPoint(s + cardLength * i / Segments, out Vector3 tangent, out Vector3 side);
            // Float: bob up and down (full once it's up at belt height, none at the slot in the floor)
            float risen = Mathf.Clamp01((p.y - centre[0].y) / radius);
            p.y += ConveyorSystem.Instance.Wobble(transform.TransformPoint(p)) * risen;
            Vector3 n = Vector3.Cross(tangent, side).normalized;
            Vector3 left = p - side * halfWidth, right = p + side * halfWidth;
            card.vertices[i * 2] = left;
            card.vertices[i * 2 + 1] = right;
            card.normals[i * 2] = n;
            card.normals[i * 2 + 1] = n;
            card.vertices[row * 2 + i * 2] = left - n * 0.004f;
            card.vertices[row * 2 + i * 2 + 1] = right - n * 0.004f;
            card.normals[row * 2 + i * 2] = -n;
            card.normals[row * 2 + i * 2 + 1] = -n;
        }
        card.mesh.vertices = card.vertices;
        card.mesh.normals = card.normals;
        card.mesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        foreach (Card c in cards) if (c.mesh != null) Destroy(c.mesh);
        if (grassMesh != null) Destroy(grassMesh);
    }
}
