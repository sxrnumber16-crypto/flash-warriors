using System.Collections.Generic;
using UnityEngine;

namespace NeonClash.View
{
    /// Simple pooled particle bursts: hit sparks, block sparks, dust puffs.
    public sealed class Particles : MonoBehaviour
    {
        private struct P
        {
            public SpriteRenderer Sr;
            public Vector2 Vel;
            public float Life, MaxLife, Grav, Drag, Grow;
            public Color Col;
        }

        private readonly List<P> _pool = new List<P>();
        private Sprite _soft;
        private Sprite _spark;

        private void Awake()
        {
            _soft = MakeSprite(32, true);
            _spark = MakeSprite(16, false);
            for (int i = 0; i < 90; i++)
            {
                var go = new GameObject("p" + i);
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 20;
                sr.enabled = false;
                _pool.Add(new P { Sr = sr, Life = -1f });
            }
        }

        private static Sprite MakeSprite(int size, bool soft)
        {
            var tex = new Texture2D(size, size);
            var px = new Color[size * size];
            float c = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = soft ? Mathf.Clamp01(1f - d) : (d < 0.7f ? 1f : Mathf.Clamp01((1f - d) * 3f));
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }

        private P? Next()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].Life < 0f)
                {
                    P p = _pool[i];
                    _pool.RemoveAt(i);
                    return p;
                }
            }
            return null;
        }

        private void Spawn(Vector2 pos, Vector2 vel, float life, float size, Color col, float grav, float drag, float grow, bool soft)
        {
            P? found = Next();
            if (found == null) return;
            P p = found.Value;
            p.Sr.sprite = soft ? _soft : _spark;
            p.Sr.enabled = true;
            p.Sr.transform.position = new Vector3(pos.x, pos.y, 0f);
            p.Sr.transform.localScale = new Vector3(size / 32f, size / 32f, 1f);
            p.Vel = vel;
            p.Life = life;
            p.MaxLife = life;
            p.Col = col;
            p.Grav = grav;
            p.Drag = drag;
            p.Grow = grow;
            p.Sr.color = col;
            _pool.Add(p);
        }

        public void HitSparks(Vector2 pos, int dir, bool heavy)
        {
            int n = heavy ? 16 : 10;
            for (int i = 0; i < n; i++)
            {
                float ang = Random.Range(-1.1f, 1.1f) + (dir > 0 ? 0f : Mathf.PI);
                float sp = Random.Range(120f, heavy ? 420f : 300f);
                var vel = new Vector2(Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp + 60f);
                Color col = i % 3 == 0 ? new Color(1f, 0.95f, 0.8f) : new Color(1f, 0.62f, 0.2f);
                Spawn(pos, vel, Random.Range(0.18f, 0.4f), Random.Range(5f, 10f), col, -500f, 2.2f, 0f, false);
            }
            Spawn(pos, Vector2.zero, 0.16f, heavy ? 46f : 32f, new Color(1f, 0.85f, 0.55f, 0.7f), 0f, 0f, 60f, true);
        }

        public void BlockSparks(Vector2 pos, int dir)
        {
            for (int i = 0; i < 7; i++)
            {
                float ang = Random.Range(-0.9f, 0.9f) + (dir > 0 ? 0f : Mathf.PI);
                float sp = Random.Range(90f, 220f);
                var vel = new Vector2(Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp + 40f);
                Spawn(pos, vel, Random.Range(0.14f, 0.3f), Random.Range(4f, 8f), new Color(0.75f, 0.85f, 1f), -400f, 2.4f, 0f, false);
            }
        }

        public void Dust(Vector2 pos, int dir, float amount)
        {
            int n = Mathf.RoundToInt(6f * amount);
            for (int i = 0; i < n; i++)
            {
                var vel = new Vector2(dir * Random.Range(20f, 90f) + Random.Range(-30f, 30f), Random.Range(15f, 70f));
                Spawn(pos + new Vector2(Random.Range(-14f, 14f), Random.Range(0f, 6f)), vel,
                    Random.Range(0.35f, 0.7f), Random.Range(12f, 24f), new Color(0.45f, 0.32f, 0.26f, 0.4f), 30f, 1.6f, 26f, true);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                P p = _pool[i];
                if (p.Life < 0f) continue;
                p.Life -= dt;
                if (p.Life < 0f)
                {
                    p.Sr.enabled = false;
                    _pool[i] = p;
                    continue;
                }
                p.Vel.y += p.Grav * dt;
                p.Vel *= Mathf.Max(0f, 1f - p.Drag * dt);
                Vector3 pos = p.Sr.transform.position;
                pos.x += p.Vel.x * dt;
                pos.y += p.Vel.y * dt;
                p.Sr.transform.position = pos;
                float t = p.Life / p.MaxLife;
                Color c = p.Col;
                c.a = p.Col.a * t;
                p.Sr.color = c;
                if (p.Grow > 0f)
                {
                    Vector3 s = p.Sr.transform.localScale;
                    float ns = s.x + p.Grow * dt / 32f;
                    p.Sr.transform.localScale = new Vector3(ns, ns, 1f);
                }
                _pool[i] = p;
            }
        }
    }
}
