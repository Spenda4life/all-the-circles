using System.Collections.Generic;
using AllTheCircles.Sim;
using UnityEngine;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Placeholder art built from primitives. Primitives get the active render pipeline's default material,
    /// so this works in both the Built-in pipeline and URP without any shader setup.
    /// </summary>
    public static class Visuals
    {
        /// <summary>Planes are drawn larger than life so they read at combat ranges.</summary>
        public const float ModelScale = 2.5f;

        public static readonly Color BlueTeam = new Color(0.30f, 0.55f, 1.00f);
        public static readonly Color RedTeam = new Color(1.00f, 0.32f, 0.25f);
        public static readonly Color Sky = new Color(0.55f, 0.70f, 0.88f);

        private static Material _trailMaterial;

        public static Color TeamColor(int team) => team == 0 ? BlueTeam : RedTeam;

        public static GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color, Vector3 localEuler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler;
            go.GetComponent<Renderer>().material.color = color;
            return go;
        }

        public static Material TrailMaterial()
        {
            if (_trailMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                _trailMaterial = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/Internal-Colored"));
            }
            return _trailMaterial;
        }

        public static TrailRenderer AddTrail(GameObject go, float time, float width, Color start, Color end)
        {
            var t = go.AddComponent<TrailRenderer>();
            t.time = time;
            t.startWidth = width;
            t.endWidth = width * 0.2f;
            t.minVertexDistance = 5f;
            t.material = TrailMaterial();
            t.startColor = start;
            t.endColor = end;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        // ------------------------------------------------------------------ environment

        public static void BuildEnvironment()
        {
            // Ground: an 80 km plane with a 1 km grid so speed and altitude read at a glance.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            Object.Destroy(ground.GetComponent<Collider>());
            ground.transform.localScale = new Vector3(8000f, 1f, 8000f);
            var mat = ground.GetComponent<Renderer>().material;
            mat.color = new Color(0.42f, 0.52f, 0.36f);
            mat.mainTexture = GridTexture();
            mat.mainTextureScale = new Vector2(80f, 80f);

            // Arena boundary ring markers.
            var ringParent = new GameObject("ArenaBoundary").transform;
            for (int i = 0; i < 72; i++)
            {
                float ang = i * Mathf.PI * 2f / 72f;
                var pos = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * SimConfig.ArenaRadius;
                Part(PrimitiveType.Cylinder, ringParent, pos + Vector3.up * 1500f, new Vector3(150f, 1500f, 150f), new Color(1f, 0.6f, 0.1f));
            }

            if (Object.FindFirstObjectByType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                sun.shadows = LightShadows.None;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = 8000f;
            RenderSettings.fogEndDistance = 60000f;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
        }

        private static Texture2D GridTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool line = x < 3 || y < 3;
                bool sub = x % 64 < 1 || y % 64 < 1;
                float v = line ? 0.55f : sub ? 0.85f : 1f;
                px[y * size + x] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            return tex;
        }

        // ------------------------------------------------------------------ aircraft

        /// <summary>Builds a simple, distinct silhouette per aircraft type. Local +Z is the nose.</summary>
        public static GameObject BuildAircraft(Aircraft a)
        {
            var root = new GameObject($"{World.TeamName(a.Team)} {a.Name}");
            var body = new GameObject("Model").transform;
            body.SetParent(root.transform, false);
            body.localScale = Vector3.one * ModelScale;

            Color c = TeamColor(a.Team);
            Color dark = c * 0.55f; dark.a = 1f;
            Color canopy = new Color(0.15f, 0.2f, 0.25f);

            switch (a.Type)
            {
                case AircraftType.Interceptor:
                    Part(PrimitiveType.Cube, body, Vector3.zero, new Vector3(2.0f, 1.8f, 22f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0, -3f), new Vector3(13f, 0.3f, 5f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(1.2f, 1.8f, -9f), new Vector3(0.3f, 3f, 3f), dark, new Vector3(0, 0, -10f));
                    Part(PrimitiveType.Cube, body, new Vector3(-1.2f, 1.8f, -9f), new Vector3(0.3f, 3f, 3f), dark, new Vector3(0, 0, 10f));
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0, -9.5f), new Vector3(7f, 0.25f, 2.5f), c);
                    break;
                case AircraftType.Dogfighter:
                    Part(PrimitiveType.Cube, body, Vector3.zero, new Vector3(1.4f, 1.6f, 15f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0, -1f), new Vector3(10f, 0.25f, 4.5f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 1.8f, -6f), new Vector3(0.3f, 3.2f, 2.5f), dark);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0, -6.5f), new Vector3(5.5f, 0.2f, 2f), c);
                    break;
                case AircraftType.MissileTruck:
                    Part(PrimitiveType.Cube, body, Vector3.zero, new Vector3(2.6f, 2.2f, 19f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0, -2f), new Vector3(13f, 0.35f, 6f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(1.3f, 2f, -7.5f), new Vector3(0.3f, 3.2f, 3f), dark);
                    Part(PrimitiveType.Cube, body, new Vector3(-1.3f, 2f, -7.5f), new Vector3(0.3f, 3.2f, 3f), dark);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0, -8f), new Vector3(7f, 0.25f, 2.5f), c);
                    // Missile rails under the wings.
                    for (int i = -2; i <= 2; i++)
                        if (i != 0) Part(PrimitiveType.Cube, body, new Vector3(i * 2.4f, -0.6f, -1f), new Vector3(0.35f, 0.35f, 4f), Color.white);
                    break;
                case AircraftType.Awacs:
                    Part(PrimitiveType.Cube, body, Vector3.zero, new Vector3(3.5f, 3.5f, 30f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0.5f, 0), new Vector3(36f, 0.4f, 4.5f), c);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 3f, -13f), new Vector3(0.4f, 5f, 3.5f), dark);
                    Part(PrimitiveType.Cube, body, new Vector3(0, 0.5f, -13.5f), new Vector3(12f, 0.3f, 2.5f), c);
                    var dome = Part(PrimitiveType.Cylinder, body, new Vector3(0, 4.5f, -3f), new Vector3(10f, 0.6f, 10f), Color.white);
                    dome.AddComponent<Spin>().DegreesPerSecond = 60f;
                    Part(PrimitiveType.Cube, body, new Vector3(0, 3f, -3f), new Vector3(0.5f, 2f, 1.5f), dark);
                    break;
                case AircraftType.Stealth:
                    Color sc = Color.Lerp(c, new Color(0.2f, 0.22f, 0.25f), 0.6f);
                    Part(PrimitiveType.Cube, body, Vector3.zero, new Vector3(3f, 1.1f, 18f), sc);
                    Part(PrimitiveType.Cube, body, new Vector3(3.5f, 0, -2.5f), new Vector3(9f, 0.25f, 5f), sc, new Vector3(0, -30f, 0));
                    Part(PrimitiveType.Cube, body, new Vector3(-3.5f, 0, -2.5f), new Vector3(9f, 0.25f, 5f), sc, new Vector3(0, 30f, 0));
                    Part(PrimitiveType.Cube, body, new Vector3(1.2f, 1.3f, -7.5f), new Vector3(0.25f, 2.6f, 2.5f), sc, new Vector3(0, 0, -30f));
                    Part(PrimitiveType.Cube, body, new Vector3(-1.2f, 1.3f, -7.5f), new Vector3(0.25f, 2.6f, 2.5f), sc, new Vector3(0, 0, 30f));
                    break;
            }
            float noseZ = a.Type == AircraftType.Awacs ? 13f : 5f;
            Part(PrimitiveType.Sphere, body, new Vector3(0, 0.9f, noseZ), new Vector3(1f, 0.8f, 2.6f), canopy);

            var trail = new GameObject("Trail");
            trail.transform.SetParent(root.transform, false);
            trail.transform.localPosition = new Vector3(0, 0, -12f * ModelScale);
            AddTrail(trail, 3f, 4f, new Color(1f, 1f, 1f, 0.35f), new Color(1f, 1f, 1f, 0f));
            return root;
        }

        public static GameObject BuildMissile(Missile m)
        {
            var go = new GameObject("Missile");
            var body = Part(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(0.8f, 0.8f, 8f), m.Kind == MissileKind.Radar ? Color.white : new Color(1f, 0.85f, 0.6f));
            body.name = "Body";
            AddTrail(go, m.Kind == MissileKind.Radar ? 8f : 5f, 6f, new Color(0.95f, 0.95f, 0.95f, 0.8f), new Color(0.9f, 0.9f, 0.9f, 0f));
            return go;
        }
    }

    public sealed class Spin : MonoBehaviour
    {
        public float DegreesPerSecond = 90f;
        private void Update() => transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.Self);
    }

    /// <summary>Short-lived effects: explosions, flares, chaff. Pooled for bullets.</summary>
    public sealed class FxSystem
    {
        private struct Fx
        {
            public Transform T;
            public float Age, Life, StartScale, EndScale;
            public Vector3 Velocity;
        }

        private readonly List<Fx> _fx = new List<Fx>();
        private readonly List<Transform> _bulletPool = new List<Transform>();
        private readonly Transform _root;

        public FxSystem(Transform root) { _root = root; }

        public void Explosion(Vector3 pos, float size)
        {
            Spawn(pos, Vector3.zero, size * 0.2f, size, 1.4f, new Color(1f, 0.55f, 0.15f));
            Spawn(pos, Vector3.zero, size * 0.1f, size * 0.6f, 0.6f, new Color(1f, 0.95f, 0.6f));
        }

        public void Flare(Vector3 pos, Vector3 vel)
        {
            for (int i = 0; i < 2; i++)
                Spawn(pos, vel * 0.6f + Random.insideUnitSphere * 30f + Vector3.down * 20f, 6f, 2f, 2.5f, new Color(1f, 0.9f, 0.5f));
        }

        public void Chaff(Vector3 pos, Vector3 vel)
        {
            Spawn(pos, vel * 0.3f, 8f, 30f, 2.5f, new Color(0.75f, 0.75f, 0.8f));
        }

        public void Spark(Vector3 pos) => Spawn(pos, Vector3.zero, 4f, 10f, 0.25f, new Color(1f, 1f, 0.6f));

        private void Spawn(Vector3 pos, Vector3 vel, float s0, float s1, float life, Color color)
        {
            var go = Visuals.Part(PrimitiveType.Sphere, _root, pos, Vector3.one * s0, color);
            _fx.Add(new Fx { T = go.transform, Life = life, StartScale = s0, EndScale = s1, Velocity = vel });
        }

        public void Update(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                f.Age += dt;
                if (f.Age >= f.Life)
                {
                    Object.Destroy(f.T.gameObject);
                    _fx.RemoveAt(i);
                    continue;
                }
                float t = f.Age / f.Life;
                float s = Mathf.Lerp(f.StartScale, f.EndScale, Mathf.Sqrt(t)) * (t > 0.7f ? Mathf.InverseLerp(1f, 0.7f, t) : 1f);
                f.T.localScale = Vector3.one * Mathf.Max(0.01f, s);
                f.T.position += f.Velocity * dt;
                _fx[i] = f;
            }
        }

        /// <summary>Draw bullets as stretched tracers from a pool.</summary>
        public void SyncBullets(List<Bullet> bullets)
        {
            while (_bulletPool.Count < bullets.Count)
            {
                var go = Visuals.Part(PrimitiveType.Cube, _root, Vector3.zero, new Vector3(0.6f, 0.6f, 25f), new Color(1f, 0.9f, 0.3f));
                _bulletPool.Add(go.transform);
            }
            for (int i = 0; i < _bulletPool.Count; i++)
            {
                var t = _bulletPool[i];
                bool on = i < bullets.Count;
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (!on) continue;
                var b = bullets[i];
                t.position = b.Position.U();
                if (b.Velocity.LengthSquared() > 1f) t.rotation = Quaternion.LookRotation(b.Velocity.U());
            }
        }

        public void Clear()
        {
            foreach (var f in _fx) if (f.T != null) Object.Destroy(f.T.gameObject);
            _fx.Clear();
            foreach (var t in _bulletPool) if (t != null) t.gameObject.SetActive(false);
        }
    }
}
