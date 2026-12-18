using UnityEngine;

namespace LMDDrone.Visual;

/// <summary>
/// The drone, built here: the game has none. Low-poly and flat-shaded like everything around it: an X frame, four motors, a body with a small camera, two lights and four props,
/// solid when still and a pale disc when spinning. Dimensions are a real 5-inch quad's.
/// </summary>
internal sealed class DroneModel
{
    /// <summary>Arm centre to motor, metres. A 5-inch quad's motors sit about 11 cm from the middle.</summary>
    private const float Arm = 0.11f;
    private const float PropRadius = 0.065f;
    private const float PropHeight = 0.038f;
    private const int PropSides = 8;

    private static readonly Color Frame = new(0.13f, 0.14f, 0.16f);
    private static readonly Color Body = new(0.2f, 0.22f, 0.25f);
    private static readonly Color Motor = new(0.55f, 0.57f, 0.6f);
    private static readonly Color PropSolid = new(0.85f, 0.42f, 0.14f);
    private static readonly Color Lens = new(0.05f, 0.05f, 0.07f);
    private static readonly Color Front = new(0.2f, 1f, 0.3f);
    private static readonly Color Rear = new(1f, 0.15f, 0.1f);
    private static readonly Color DiscColor = new(0.6f, 0.45f, 0.35f);

    private GameObject _root;
    private readonly Transform[] _props = new Transform[4];
    private readonly MeshRenderer[] _blades = new MeshRenderer[4];
    private readonly MeshRenderer[] _discs = new MeshRenderer[4];
    private readonly MeshRenderer[] _shadowDiscs = new MeshRenderer[4];
    private bool _shadowOnly;
    private readonly List<MeshRenderer> _bodyParts = new();
    private readonly List<MeshRenderer> _solids = new();
    private readonly List<MeshRenderer> _glows = new();
    private float _spin;

    public bool Built => _root != null;

    public void Show(bool show)
    {
        if (_root != null)
        {
            _root.SetActive(show);
        }
    }

    /// <summary>Unseen by the camera but still throwing its shadow, for flying on board. Its shadow is the whole cost: about 30 small boxes in the shadow map.</summary>
    public void ShadowOnly(bool only)
    {
        var mode = only ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (var solid in _solids)
        {
            solid.shadowCastingMode = mode;
        }

        foreach (var glow in _glows)
        {
            glow.enabled = !only;
        }

        _shadowOnly = only;
        ShowProps();
    }

    /// <summary>Only the props show, for a camera mounted on the frame: the rest would fill the picture.</summary>
    public void PropsOnly(bool only)
    {
        foreach (var part in _bodyParts)
        {
            part.enabled = !only;
        }
    }

    public Vector3 Position { get; private set; }

    public Quaternion Rotation { get; private set; } = Quaternion.identity;

    public void Place(Vector3 position, Quaternion rotation, float scale)
    {
        Position = position;
        Rotation = rotation;
        _root.transform.SetPositionAndRotation(position, rotation);
        _root.transform.localScale = Vector3.one * scale;
    }

    /// <summary>
    /// The props by thrust, in one even change with no switch point: off, still blades; hover, blades turning as fast as the eye can follow (faster they'd
    /// strobe at 60 or 240 fps); from just past hover the blades thin away as a pale disc comes in, in a straight line with thrust; on to full blast the disc
    /// gets denser. The same in the picture and in the shadow, where the disc is a dithered, lighter shadow.
    /// </summary>
    public void Spin(float thrust, float dt)
    {
        _thrust = thrust;
        _spin = Mathf.Repeat(_spin + Mathf.Min(thrust * 6000f, TurnCap) * dt, 360f);
        for (var i = 0; i < 4; i++)
        {
            _props[i].localRotation = Quaternion.Euler(0f, i % 2 == 0 ? _spin : -_spin, 0f);
        }

        ShowProps();
    }

    private void ShowProps()
    {
        if (_root == null)
        {
            return;
        }

        var disc = DiscShare(_thrust);
        var blast = BlastShare(_thrust);
        var bladeWidth = 1f - disc;
        _discMaterial.color = new Color(DiscColor.r, DiscColor.g, DiscColor.b, Mathf.Lerp(0f, DiscAlphaFast, disc) + (DiscAlphaBlast - DiscAlphaFast) * blast);
        _discMaterial.SetColor("_TintColor", _discMaterial.color);
        var cover = ShadowCover(disc, blast);
        if (_shadowCutout)
        {
            // A texel keeps its shadow where its dither threshold is over the cutoff: the share of thresholds above it is the cover.
            _shadowDiscMaterial.SetFloat("_Cutoff", Cutoff(cover));
        }
        else
        {
            _shadowDiscMaterial.color = new Color(0f, 0f, 0f, cover);
        }
        for (var i = 0; i < 4; i++)
        {
            _blades[i].enabled = bladeWidth > 0.01f;
            _blades[i].transform.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, bladeWidth));
            _discs[i].enabled = !_shadowOnly && disc > 0.01f;
            _shadowDiscs[i].enabled = disc > 0.01f;
        }
    }

    /// <summary>How far the disc has come in, and the blades gone: a straight line from hover (<see cref="DiscFrom"/>) to <see cref="DiscFull"/>.</summary>
    public static float DiscShare(float thrust) => Mathf.InverseLerp(DiscFrom, DiscFull, thrust);

    /// <summary>How far on from a whole disc to full blast, where the disc is densest.</summary>
    public static float BlastShare(float thrust) => Mathf.InverseLerp(DiscFull, 1f, thrust);

    /// <summary>The share of the disc's area that throws shadow: none at hover, a light grey when whole, a little more at full blast.</summary>
    public static float ShadowCover(float disc, float blast) => ShadowCoverWhole * disc + (ShadowCoverBlast - ShadowCoverWhole) * blast;

    /// <summary>Degrees a second the blades show: about 23 a frame at 60, a quick turn of a two-blade prop.</summary>
    private const float TurnCap = 1400f;

    /// <summary>Hover is 0.2 (Advanced, and Simple standing still): blades, turning. Past it the blades give way to the disc over a wide range (Simple: 9 m/s).</summary>
    private const float DiscFrom = 0.2f;
    private const float DiscFull = 0.65f;

    /// <summary>The picture's disc: faint when fast, denser at full blast.</summary>
    private const float DiscAlphaFast = 0.12f;
    private const float DiscAlphaBlast = 0.28f;

    /// <summary>The shadow's disc: a fine dither of holes, which the soft shadow filter averages into a grey lighter than the frame's.</summary>
    private const float ShadowCoverWhole = 0.25f;
    private const float ShadowCoverBlast = 0.45f;

    /// <summary>
    /// The dither: 256 thresholds, each once, shuffled (an ordered pattern beat against the shadow map's texels into blotches), and its cells across a prop
    /// disc, a few to a shadow texel, so the soft shadow filter averages them into an even grey.
    /// </summary>
    private const int DitherSize = 16;
    private const float DitherCellsAcross = 64f;

    private float _thrust;
    private Material _discMaterial;
    private Material _shadowDiscMaterial;
    private bool _shadowCutout;

    public void Build(Material template)
    {
        _root = new GameObject("LMDDrone_Model");
        UnityEngine.Object.DontDestroyOnLoad(_root);

        Part("frame", Mesher.Box(new Vector3(0.05f, 0.012f, 0.11f)), Vector3.zero, Frame, template);
        var discMesh = Mesher.Cylinder(PropRadius, 0.001f, 16);
        var shadowDiscMesh = Mesher.Disc(PropRadius, 16);
        var shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        _discMaterial = new Material(shader != null ? shader : Shader.Find("UI/Default"));
        _shadowDiscMaterial = DitherShadow(out _shadowCutout);
        for (var i = 0; i < 4; i++)
        {
            var x = i < 2 ? 1f : -1f;
            var z = i % 3 == 0 ? 1f : -1f;
            var at = new Vector3(x, 0f, z) * (Arm * 0.7071f);
            Part("arm", Mesher.Box(new Vector3(0.018f, 0.006f, Arm)), at * 0.5f, Frame, template).localRotation = Quaternion.Euler(0f, Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg, 0f);
            Part("motor", Mesher.Cylinder(0.014f, 0.02f, PropSides), at + Vector3.up * 0.016f, Motor, template);

            var hub = new GameObject("prop").transform;
            hub.SetParent(_root.transform, false);
            hub.localPosition = at + Vector3.up * PropHeight;
            _props[i] = hub;
            _blades[i] = Blade(hub, template);
            _solids.Add(_blades[i]);
            _discs[i] = Piece("disc", discMesh, hub, Vector3.zero, PropSolid, template);
            _discs[i].sharedMaterial = _discMaterial;
            _discs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _discs[i].enabled = false;

            // On the frame, not the turning hub: the dither stays put, so the shadow doesn't shimmer.
            _shadowDiscs[i] = Piece("shadow disc", shadowDiscMesh, _root.transform, hub.localPosition, PropSolid, template);
            _shadowDiscs[i].sharedMaterial = _shadowDiscMaterial;
            _shadowDiscs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            _shadowDiscs[i].enabled = false;
        }

        Part("body", Mesher.Box(new Vector3(0.042f, 0.032f, 0.09f)), Vector3.up * 0.024f, Body, template);
        Part("battery", Mesher.Box(new Vector3(0.036f, 0.022f, 0.066f)), Vector3.up * 0.052f, Motor * 0.6f, template);
        Part("camera", Mesher.Box(new Vector3(0.024f, 0.024f, 0.022f)), new Vector3(0f, 0.022f, 0.052f), Lens, template);
        Glow("front light", new Vector3(0f, 0.012f, 0.112f), Front);
        Glow("rear light", new Vector3(0f, 0.012f, -0.112f), Rear);
        _root.SetActive(false);
    }

    private Transform Part(string name, Mesh mesh, Vector3 at, Color color, Material template)
    {
        var part = Piece(name, mesh, _root.transform, at, color, template);
        _bodyParts.Add(part);
        _solids.Add(part);
        return part.transform;
    }

    private static MeshRenderer Piece(string name, Mesh mesh, Transform parent, Vector3 at, Color color, Material template)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Tint(template, color);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return renderer;
    }

    private static Material Tint(Material template, Color color)
    {
        var material = new Material(template);
        material.color = color;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        material.mainTexture = null;
        return material;
    }

    private void Glow(string name, Vector3 at, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root.transform, false);
        go.transform.localPosition = at;
        go.AddComponent<MeshFilter>().sharedMesh = Mesher.Box(Vector3.one * 0.008f);
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Unlit(color);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _bodyParts.Add(renderer);
        _glows.Add(renderer);
    }

    private static MeshRenderer Blade(Transform hub, Material template) => Piece("blade", Mesher.Box(new Vector3(PropRadius * 2f, 0.002f, 0.014f)), hub, Vector3.zero, PropSolid, template);

    /// <summary>
    /// The disc's shadow material: the legacy cutout shader (its shadow pass alpha-tests with no keyword, so no stripped variant) on an ordered dither, the
    /// cutoff picking how many holes. Without it, the Standard shader's Fade mode, which this build showed solid.
    /// </summary>
    private static Material DitherShadow(out bool cutout)
    {
        var shader = Shader.Find("Legacy Shaders/Transparent/Cutout/VertexLit");
        cutout = shader != null;
        Mod.Log.Msg("Prop disc shadow: " + (cutout ? "dithered cutout" : "Standard fade (cutout shader missing)"));
        if (!cutout)
        {
            return FadeShadow();
        }

        var texture = new Texture2D(DitherSize, DitherSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var ranks = DitherRanks();
        var pixels = new Color32[ranks.Length];
        for (var i = 0; i < ranks.Length; i++)
        {
            pixels[i] = new Color32(0, 0, 0, ranks[i]);
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var material = new Material(shader) { mainTexture = texture, mainTextureScale = Vector2.one * (DitherCellsAcross / DitherSize) };
        material.SetFloat("_Cutoff", 1f);
        return material;
    }

    /// <summary>The dither's alphas: 0 to 255, each once, in a fixed shuffle.</summary>
    public static byte[] DitherRanks()
    {
        var ranks = new byte[DitherSize * DitherSize];
        for (var i = 0; i < ranks.Length; i++)
        {
            ranks[i] = (byte)i;
        }

        var random = new System.Random(28);
        for (var i = ranks.Length - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (ranks[i], ranks[j]) = (ranks[j], ranks[i]);
        }

        return ranks;
    }

    /// <summary>The alpha test's cutoff that keeps this share of the cells: those of alpha k and up, k = 256 × (1 - cover), half a step below.</summary>
    public static float Cutoff(float cover) => (Mathf.Round(256f * (1f - cover)) - 0.5f) / 255f;

    private static Material FadeShadow()
    {
        var material = new Material(Shader.Find("Standard"));
        material.SetFloat("_Mode", 2f);
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.EnableKeyword("_ALPHABLEND_ON");
        material.renderQueue = 3000;
        return material;
    }

    /// <summary>The UI's shader: this build is sure to carry it, and it draws on a mesh like any other, unlit.</summary>
    private static Material Unlit(Color color)
    {
        var material = new Material(Shader.Find("UI/Default"));
        material.color = color;
        return material;
    }

    /// <summary>The meshes: hard edges, so each face has its own corners and takes the light as one flat colour.</summary>
    private static class Mesher
    {
        public static Mesh Box(Vector3 size)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            AddBox(size, Quaternion.identity, vertices, triangles);
            return Finish(vertices, triangles);
        }

        private static void AddBox(Vector3 size, Quaternion turn, List<Vector3> vertices, List<int> triangles)
        {
            var h = size * 0.5f;
            var corners = new[]
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            };
            var faces = new[]
            {
                new[] { 0, 3, 2, 1 }, new[] { 5, 6, 7, 4 }, new[] { 4, 7, 3, 0 },
                new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 }, new[] { 4, 0, 1, 5 },
            };
            foreach (var face in faces)
            {
                var start = vertices.Count;
                foreach (var corner in face)
                {
                    vertices.Add(turn * corners[corner]);
                }

                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
        }

        public static Mesh Cylinder(float radius, float height, int sides)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var top = height * 0.5f;
            for (var i = 0; i < sides; i++)
            {
                var a = Ring(i, sides, radius);
                var b = Ring(i + 1, sides, radius);
                var start = vertices.Count;
                vertices.AddRange(new[] { a - Vector3.up * top, a + Vector3.up * top, b + Vector3.up * top, b - Vector3.up * top });
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                start = vertices.Count;
                vertices.AddRange(new[] { Vector3.up * top, b + Vector3.up * top, a + Vector3.up * top });
                triangles.AddRange(new[] { start, start + 1, start + 2 });
                start = vertices.Count;
                vertices.AddRange(new[] { -Vector3.up * top, a - Vector3.up * top, b - Vector3.up * top });
                triangles.AddRange(new[] { start, start + 1, start + 2 });
            }

            return Finish(vertices, triangles);
        }

        /// <summary>A flat disc mapped across once for the dither. Each face has its own corners: shared ones would get no normal, and the shadow pass drops those.</summary>
        public static Mesh Disc(float radius, int sides)
        {
            var n = sides + 1;
            var vertices = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var triangles = new int[sides * 6];
            for (var i = 0; i < n; i++)
            {
                var at = i == 0 ? Vector3.zero : Ring(i - 1, sides, radius);
                vertices[i] = vertices[i + n] = at;
                uv[i] = uv[i + n] = new Vector2(at.x / (2f * radius) + 0.5f, at.z / (2f * radius) + 0.5f);
            }

            for (var i = 0; i < sides; i++)
            {
                var a = i + 1;
                var b = (i + 1) % sides + 1;
                new[] { 0, a, b, n, n + b, n + a }.CopyTo(triangles, i * 6);
            }

            var mesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Ring(int i, int sides, float radius)
        {
            var angle = i * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
        }

        private static Mesh Finish(List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh();
            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
