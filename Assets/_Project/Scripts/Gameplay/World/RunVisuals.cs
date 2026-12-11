using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// As fitas na rua (uma fita colorida girando a 0,8 u; ouro maior) e o confete na coleta. Mostra so as fitas
    /// das proximas ~6 batidas de pista; esconde as coletadas/perdidas. Fitas tremem com uSnapK 0,5 (REV_ARTE §b2).
    /// </summary>
    public sealed class RunVisuals : MonoBehaviour
    {
        GameContext g;
        readonly Dictionary<Fita, Transform> live = new();
        readonly Stack<Transform> pool = new(), poolGold = new();
        Mesh ribbon, ribbonGold;
        Material mat;
        ParticleSystem confetti;
        static readonly Color[] Cores = { LBMath.Hex("#D7263D"), LBMath.Hex("#1B4FBF"), LBMath.Hex("#2FBF71"), LBMath.Hex("#FF3FA4"), LBMath.Hex("#FF7A1A"), LBMath.Hex("#7B2CBF") };

        public void Init(GameContext ctx)
        {
            g = ctx;
            mat = new Material(Shader.Find("LevantaBoi/PSX Lit")) { name = "PSX_Fita" };
            mat.SetFloat("_SnapK", 0.5f); mat.SetFloat("_Cull", 0); mat.SetFloat("_Unlit", 0.55f);
            ribbon = BuildRibbon(false); ribbonGold = BuildRibbon(true);
            confetti = BuildConfetti();
            g.events.RunCollect += OnCollect;
        }

        void OnDestroy() { if (g != null) g.events.RunCollect -= OnCollect; }

        Mesh BuildRibbon(bool gold)
        {
            var k = new MeshKit();
            int n = 6; float h = gold ? 1.3f : 0.95f, w = gold ? 0.32f : 0.2f;
            for (int i = 0; i < n; i++)
            {
                float y0 = -i * h / n, y1 = -(i + 1) * h / n, x0 = Mathf.Sin(i * 0.9f) * 0.12f, x1 = Mathf.Sin((i + 1) * 0.9f) * 0.12f;
                var c = gold ? LBMath.Hex(i % 2 == 0 ? "#FFC233" : "#FFE58A") : Color.white * (1 - i * 0.06f);
                c.a = 1;
                k.Quad(new Vector3(x0 - w, y0, 0), new Vector3(x0 + w, y0, 0), new Vector3(x1 + w, y1, 0), new Vector3(x1 - w, y1, 0), c, true);
            }
            k.Box(new Vector3(0, 0.05f, 0), new Vector3(w * 2.4f, 0.12f, 0.12f), gold ? LBMath.Hex("#FFE2A0") : LBMath.Hex("#F1E6CC"));
            return k.Build(gold ? "fita_ouro" : "fita");
        }

        ParticleSystem BuildConfetti()
        {
            var go = new GameObject("Confete"); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.startLifetime = 0.9f; main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f); main.gravityModifier = 1.2f; main.maxParticles = 600; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Gradient { colorKeys = new[] { new GradientColorKey(Cores[0], 0), new GradientColorKey(Cores[1], 0.33f), new GradientColorKey(LBMath.Hex("#FFC233"), 0.66f), new GradientColorKey(Cores[2], 1) } }) { mode = ParticleSystemGradientMode.RandomColor };
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Confete" };
            return ps;
        }

        void OnCollect(NoteEvent e)
        {
            var pos = e.pos; int n = e.gold ? 40 : 10;
            g.At(e.dsp, () => { confetti.transform.position = pos; confetti.Emit(n); });
        }

        public void Burst(Vector3 pos, int n) { confetti.transform.position = pos; confetti.Emit(n); }

        void LateUpdate()
        {
            if (g == null || g.chart == null) return;
            double sb = g.SbNow; float tbNow = g.stage.tb;
            var toRemove = new List<Fita>();
            foreach (var kv in live) if (kv.Key.state != ItemState.None || kv.Key.b < sb - 1) toRemove.Add(kv.Key);
            foreach (var f in toRemove) { var t = live[f]; t.gameObject.SetActive(false); (f.gold ? poolGold : pool).Push(t); live.Remove(f); }
            foreach (var f in g.chart.fitas)
            {
                if (f.b < sb - 0.5) continue;
                float tb = (float)g.beatMap.TB(f.b);
                if (tb > tbNow + 7) break;
                if (f.state != ItemState.None || live.ContainsKey(f)) continue;
                var t = Get(f.gold);
                var s = g.track.Sample(tb);
                t.SetPositionAndRotation(s.Lateral(f.x) + Vector3.up * (f.gold ? 1.9f : 1.5f), Quaternion.LookRotation(s.tangent, Vector3.up));
                var mr = t.GetComponent<MeshRenderer>(); var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", f.gold ? Color.white : Cores[(f.m + f.line) % Cores.Length]); mr.SetPropertyBlock(mpb);
                live[f] = t;
            }
            float spin = (float)(sb * 180 % 360);
            var cam = Camera.main; var cp = cam ? cam.transform.position : Vector3.one * 1e6f;
            foreach (var kv in live)
            {
                kv.Value.localRotation = Quaternion.Euler(0, spin + kv.Key.i * 37, Mathf.Sin((float)sb * 3 + kv.Key.i) * 8);
                kv.Value.localScale = Vector3.one * NearLensScale(Vector3.Distance(kv.Value.position + Vector3.down * 0.5f, cp));
            }
        }

        /// <summary>Regra de perto da lente das fitas (props.js do protoF: some a menos de sqrt(12) ~ 3,46 u da camera).
        /// Com a camera frontal as fitas que ainda vao chegar passam por dentro da lente (era o "borrao azul" do sb 60).
        /// Encolhe de 3,9 u ate sumir em 3,0 u (escala, nao SetActive: o pool usa o ativo).</summary>
        public static float NearLensScale(float d)
        {
            float k = Mathf.Clamp01((d - NearHide) / (NearFull - NearHide)); k = k * k * (3 - 2 * k);
            return k < 0.02f ? 0.0001f : k;
        }
        public const float NearHide = 3.0f, NearFull = 3.9f;

        Transform Get(bool gold)
        {
            var st = gold ? poolGold : pool;
            if (st.Count > 0) { var t = st.Pop(); t.gameObject.SetActive(true); return t; }
            var go = MeshKit.Spawn(gold ? "Fita_Ouro" : "Fita", gold ? ribbonGold : ribbon, mat, transform);
            return go.transform;
        }
    }
}
