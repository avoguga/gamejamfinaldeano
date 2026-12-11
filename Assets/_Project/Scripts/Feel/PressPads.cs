using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// Playtest do usuario (12/2026): a marca de apertar da corrida sai do HUD e vira OBJETO no mundo. Para cada obstaculo de
    /// tecla (banco, platibanda, mascarado, cesto) um "espelho de chao" de guerreiro fica pintado nas pedras, NO obstaculo:
    /// rosacea de chita (petalas vermelho/amarelo/verde/azul), espelhinhos em volta e miolo de ouro, com contorno escuro grosso.
    /// Dois mastrinhos com bandeirola nas bordas marcam o portao e tremulam mais rapido conforme a batida chega.
    /// Tempo (so a partir do hitSb que o gameplay publica; nada aqui mexe em janela, julgamento ou relogio):
    ///  - aproximacao (lead batidas, 2 no NORMAL): um aro grosso creme fecha de RApproach ate a borda em degraus de 1/4 de
    ///    batida; em cada batida inteira da contagem o aro e os espelhinhos acendem em ouro claro;
    ///  - AGORA (de -0,06 a +NowBeats batida): o aro trava na borda, a rosacea vira branco/ouro e 8 raios de ouro saem no chao;
    ///  - acerto: ouro, o aro abre ate 2,6 u e somem (o estilhaco/confete fica com o FeelDirector); erro: cinza, afunda e encolhe.
    /// REDUZIR MOVIMENTO: aro de tamanho fixo (so a cor diz o tempo: creme, ouro claro na batida, ouro no AGORA), bandeirola parada.
    /// REDUZIR FLASHES (e o teto de 3 brilhos por segundo): sem branco; o AGORA e o acerto ficam em ouro.
    /// Obstaculo largo (platibanda, halfW >= 2,5): o espelho vira prancha de saida logo ANTES da mureta (senao a mureta o esconde),
    /// na raia do Tonho ate meia batida antes, depois trava. Regra de perto da lente: a menos de ~5 u da camera encolhe e some.
    /// </summary>
    public sealed class PressPads
    {
        public const float R0 = 1.3f, RApproach = 2.9f, Thick = 0.3f, Lift = 0.07f, NowBeats = 0.25f, NowEarly = 0.06f;
        public const int Seg = 32;
        enum St { Wait, Ok, Miss }
        sealed class Pad
        {
            public Vector3 pos, right, fwd, up; public double hitSb, lead; public string kind; public float halfW, laneX; public bool laneLocked;
            public St st; public float t; public bool bright; public bool auto;
        }
        readonly List<Pad> pads = new();
        Mesh mesh; Material mat; Texture2D tex; GameObject go;
        readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
        static readonly Color[] Petala = { Hex("#C21E3A"), Hex("#F2B822"), Hex("#138A4A"), Hex("#2457D6") };
        internal static readonly Color Contorno = Hex("#241A44"), Creme = Hex("#F2E2C4"), Ouro = Hex("#FFC233"), OuroL = Hex("#FFE58A"),
            Cinza = Hex("#8A8296"), CinzaE = Hex("#5E586A"), Espelho = Hex("#DDE8F4"), Branco = Color.white, Madeira = Hex("#5A3424");

        // teto de brilhos (SPEC: no maximo 3 flashes claros por segundo, somando todos os espelhos)
        readonly Queue<float> flashes = new();
        bool TakeFlash(float now)
        {
            while (flashes.Count > 0 && now - flashes.Peek() > 1f) flashes.Dequeue();
            if (flashes.Count >= 3) return false;
            flashes.Enqueue(now); return true;
        }

        public int Count => pads.Count;

        /// <summary>Aviso do gameplay. O 2o aviso do mesmo item (cesto: posicao final do chute) so atualiza a posicao.</summary>
        public void Add(Vector3 pos, Vector3 right, Vector3 fwd, double hitSb, double warnSb, string kind, float halfW, bool auto = false)
        {
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.Cross(right, Vector3.up);
            right.Normalize(); fwd.Normalize();
            var up = Vector3.Cross(fwd, right); if (up.y < 0) up = -up; if (up.sqrMagnitude < 1e-4f) up = Vector3.up; up.Normalize();
            foreach (var p in pads)
                if (p.kind == kind && System.Math.Abs(p.hitSb - hitSb) < 0.01) { p.pos = pos; p.right = right; p.fwd = fwd; p.up = up; return; }
            if (halfW >= 2.5f) pos -= fwd * (R0 + 0.35f);
            pads.Add(new Pad { pos = pos, right = right, fwd = fwd, up = up, hitSb = hitSb, lead = System.Math.Max(1, System.Math.Min(3, hitSb - warnSb)), kind = kind, halfW = halfW, auto = auto });
        }

        /// <summary>Resolve o espelho mais perto de sb (ate 1 batida). kind null = qualquer.</summary>
        public void Resolve(double sb, bool ok, string kind = null)
        {
            Pad best = null; double bd = 1.0;
            foreach (var p in pads)
            {
                if (p.st != St.Wait || p.auto || (kind != null && p.kind != kind)) continue;   // o automatico se resolve sozinho
                double d = System.Math.Abs(p.hitSb - sb); if (d < bd) { bd = d; best = p; }
            }
            if (best != null) { best.st = ok ? St.Ok : St.Miss; best.t = 0; best.bright = false; }
        }

        /// <summary>Posicao de um espelho ainda ativo perto de hitSb (para confete/estilhaco no chao).</summary>
        public bool PosOf(double sb, out Vector3 pos)
        {
            pos = default; double bd = 1.0; bool found = false;
            foreach (var p in pads) { double d = System.Math.Abs(p.hitSb - sb); if (d < bd) { bd = d; pos = Center(p); found = true; } }
            return found;
        }

        public void Clear() { pads.Clear(); if (mesh) mesh.Clear(); }

        public void Ensure(Transform parent, Shader sh)
        {
            if (mesh || !sh) return;
            tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Feel_Branco3" };
            var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255); tex.SetPixels32(px); tex.Apply();
            mat = new Material(sh) { name = "Feel_EspelhoChao", renderQueue = 3004 };
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_FogK", 0.12f);
            mat.SetFloat("_SnapK", 0); mat.SetFloat("_Exact", 1);   // sem snap (aro nao vira tracejado a 480x270) e cor exata
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mesh = new Mesh { name = "Feel_EspelhoChao" }; mesh.MarkDynamic();
            go = new GameObject("Feel_PressPads") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        public void Destroy() { if (go) Object.Destroy(go); if (mesh) Object.Destroy(mesh); if (mat) Object.Destroy(mat); if (tex) Object.Destroy(tex); }

        /// <summary>Aparencia de um espelho esperando, por batidas que faltam (k). Publico para teste.</summary>
        public struct Look
        {
            public float r;          // raio do aro de aproximacao
            public Color ring, disc; // cor do aro; tinta por cima da rosacea (alpha = quanto)
            public bool now, beat;   // AGORA; acende da contagem
            public float flutter;    // Hz da bandeirola (0 = parada)
        }

        public static Look LookAt(double k, double lead, float motionK, bool brightOk)
        {
            var l = new Look();
            if (k <= NowEarly && k > -NowBeats)
            {
                l.now = true; l.r = R0; l.ring = brightOk ? Branco : Ouro; l.disc = brightOk ? new Color(1, 1, 1, 0.75f) : new Color(Ouro.r, Ouro.g, Ouro.b, 0.6f);
                l.flutter = 0; return l;
            }
            float kq = Mathf.Floor((float)k * 4f) / 4f;   // fecha em degraus de 1/4 de batida (PSX)
            l.r = motionK > 0 ? R0 + (RApproach - R0) * Mathf.Clamp01(kq / (float)System.Math.Max(1, lead)) : R0 + 0.3f;
            float ph = (float)(k - System.Math.Floor(k));
            l.beat = ph > 0.875f || ph < 0.0001f;   // logo depois de cada batida inteira da contagem
            float near = 1 - Mathf.Clamp01((float)(k / System.Math.Max(1, lead)));
            l.ring = l.beat ? OuroL : motionK > 0 ? Creme : Color.Lerp(Creme, Ouro, Mathf.Floor(near * 3) / 3f);
            l.disc = new Color(0, 0, 0, 0);
            l.flutter = motionK > 0 ? 2f + 7f * near : 0;
            return l;
        }

        Vector3 Center(Pad p) => p.pos + p.right * p.laneX;

        public void Build(Camera cam, float dt, double sb, float motionK, bool flashOk, bool hidden, Vector3 playerPos)
        {
            if (!mesh) return;
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one;
            float now = Time.unscaledTime;
            for (int i = pads.Count - 1; i >= 0; i--)
            {
                var p = pads[i]; double k = p.hitSb - sb;
                if (p.st == St.Wait && p.auto && k <= 0) { p.st = St.Ok; p.t = 0; p.bright = false; }   // Rodada 5: o Tonho passou sozinho: ouro e abre
                if (p.st != St.Wait) p.t += dt;
                bool gone = p.st == St.Ok ? p.t > 0.35f : p.st == St.Miss ? p.t > 0.6f : k < -0.9;
                if (gone) { pads.RemoveAt(i); continue; }
                if (k > p.lead + 0.25 || hidden || !cam) continue;
                // obstaculo largo: o espelho segue a raia do Tonho ate meia batida antes (depois trava para o AGORA ler parado)
                if (p.halfW >= 2.5f && !p.laneLocked)
                {
                    float lx = Vector3.Dot(playerPos - p.pos, p.right);
                    p.laneX = Mathf.Clamp(lx, -(p.halfW - R0), p.halfW - R0);
                    if (k < 0.5) p.laneLocked = true;
                }
                var ctr = Center(p) + p.up * Lift;
                // regra de perto da lente (como os obstaculos): camera de frente no mascarado passa por cima do espelho
                float lens = Mathf.Clamp01((Vector3.Distance(cam.transform.position, ctr) - 2.5f) / 2.5f);
                if (lens <= 0.01f) continue;
                lensK = lens;
                if (p.st == St.Ok)
                {
                    float q = Mathf.Floor(p.t * 12f) / 12f / 0.35f;
                    float r = motionK > 0 ? Mathf.Lerp(R0, 2.6f, q) : R0 + 0.3f;
                    Rosette(p, ctr, 1, new Color(Ouro.r, Ouro.g, Ouro.b, q < 0.4f && flashOk ? 0.85f : 0.5f), q < 0.4f ? Ouro : OuroL);
                    Ring(p, ctr, r, Thick + 0.14f, Contorno); Ring(p, ctr, r, Thick, q < 0.5f ? OuroL : Ouro);
                    Poles(p, ctr, 0, Ouro, 1);
                    continue;
                }
                if (p.st == St.Miss)
                {
                    float q = Mathf.Floor(p.t * 12f) / 12f / 0.6f;
                    float s = motionK > 0 ? Mathf.Lerp(1, 0.55f, q) : 1;
                    var sunk = ctr - p.up * (motionK > 0 ? 0.05f * q : 0);
                    Rosette(p, sunk, s, new Color(Cinza.r, Cinza.g, Cinza.b, 0.85f), CinzaE);
                    Poles(p, sunk, 0, Cinza, motionK > 0 ? Mathf.Lerp(1, 0.6f, q) : 1, true);
                    continue;
                }
                if (k <= -NowBeats)
                {   // passou sem aperto e sem batida (desviou pela raia): apaga sem julgar
                    Rosette(p, ctr, 1, new Color(Creme.r, Creme.g, Creme.b, 0.5f), Contorno);
                    Poles(p, ctr, 0, Creme, 1);
                    continue;
                }
                var l = LookAt(k, p.lead, motionK, flashOk);
                if (l.now && !p.bright && flashOk) p.bright = TakeFlash(now) ? true : p.bright;
                if (l.now && !p.bright) { l.ring = Ouro; l.disc = new Color(Ouro.r, Ouro.g, Ouro.b, 0.6f); }
                Rosette(p, ctr, 1, l.disc, l.beat || l.now ? OuroL : Espelho);
                if (l.now) Rays(p, ctr, l.ring == Branco ? OuroL : Ouro);
                Ring(p, ctr, l.r, Thick + 0.14f, Contorno);
                Ring(p, ctr, l.r, Thick, l.ring);
                float wave = l.flutter > 0 ? Mathf.Sin(Mathf.Floor(now * 12f) / 12f * Mathf.PI * 2 * l.flutter) : 0;
                Poles(p, ctr, wave, l.now ? Ouro : l.beat ? OuroL : Petala[(int)System.Math.Floor(p.hitSb) & 3], 1);
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            if (cam) mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 600);
        }

        // ---------------------------------------------------------------- formas (todas no plano do chao do espelho)
        float lensK = 1;
        Vector3 On(Pad p, Vector3 ctr, float a, float r) => ctr + (p.right * Mathf.Cos(a) + p.fwd * Mathf.Sin(a)) * (r * lensK);

        void Add(Vector3 pos, Color col) { v.Add(pos); c.Add(col.linear); uv.Add(new Vector2(0.5f, 0.5f)); }
        void TriAdd(int a, int b, int d) { tri.Add(a); tri.Add(b); tri.Add(d); tri.Add(a); tri.Add(d); tri.Add(b); }   // face dupla

        void Ring(Pad p, Vector3 ctr, float r, float w, Color col)
        {
            int b = v.Count;
            for (int s = 0; s <= Seg; s++)
            {
                float a = s * Mathf.PI * 2 / Seg;
                Add(On(p, ctr, a, r - w * 0.5f), col); Add(On(p, ctr, a, r + w * 0.5f), col);
                if (s < Seg) { int i = b + s * 2; TriAdd(i, i + 1, i + 3); TriAdd(i, i + 3, i + 2); }
            }
        }

        void Disc(Pad p, Vector3 ctr, float r0, float r1, float a0, float a1, Color col)
        {
            int b = v.Count;
            Add(On(p, ctr, a0, r0), col); Add(On(p, ctr, a0, r1), col); Add(On(p, ctr, a1, r1), col); Add(On(p, ctr, a1, r0), col);
            TriAdd(b, b + 1, b + 2); TriAdd(b, b + 2, b + 3);
        }

        /// <summary>Rosacea de chita: contorno escuro, 12 petalas, 8 espelhinhos, miolo de ouro. tint.a mistura a tinta por cima.</summary>
        void Rosette(Pad p, Vector3 ctr, float s, Color tint, Color mirror)
        {
            float R = R0 * s; var up = p.up * 0.004f;
            Color T(Color baseC) => tint.a > 0 ? Color.Lerp(baseC, new Color(tint.r, tint.g, tint.b), tint.a) : baseC;
            const int N = 12;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                Disc(p, ctr, 0, R + 0.1f, a0, a1, Contorno);
            }
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                Disc(p, ctr + up, 0.34f * s, R - 0.04f, a0 + 0.03f, a1 - 0.03f, T(Petala[i & 3]));
            }
            for (int i = 0; i < 8; i++)
            {   // espelhinho: losango deitado
                float a = (i + 0.5f) * Mathf.PI * 2 / 8; var m = On(p, ctr + up * 2, a, R * 0.68f);
                var dr = (p.right * Mathf.Cos(a) + p.fwd * Mathf.Sin(a)); var dt = Vector3.Cross(p.up, dr);
                float h = 0.17f * s, w = 0.1f * s; int b = v.Count; var mc = T(mirror);
                Add(m - dr * h, mc); Add(m + dt * w, mc); Add(m + dr * h, mc); Add(m - dt * w, mc);
                TriAdd(b, b + 1, b + 2); TriAdd(b, b + 2, b + 3);
            }
            for (int i = 0; i < 8; i++) { float a0 = i * Mathf.PI / 4, a1 = (i + 1) * Mathf.PI / 4; Disc(p, ctr + up * 2, 0, 0.3f * s, a0, a1, T(Ouro)); }
        }

        void Rays(Pad p, Vector3 ctr, Color col)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4 + Mathf.PI / 8;
                Disc(p, ctr, R0 + 0.22f, R0 + 0.62f, a - 0.11f, a + 0.11f, Contorno);
                Disc(p, ctr + p.up * 0.004f, R0 + 0.26f, R0 + 0.58f, a - 0.07f, a + 0.07f, col);
            }
        }

        /// <summary>Dois mastrinhos (portao) nas bordas, com bandeirola triangular que tremula (wave -1..1).</summary>
        void Poles(Pad p, Vector3 ctr, float wave, Color flag, float hk, bool grey = false)
        {
            float h = 1.55f * hk * lensK;
            foreach (var sd in new[] { -1f, 1f })
            {
                var basePt = ctr + p.right * sd * (R0 + 0.2f) * lensK;
                Box(basePt + p.up * h * 0.5f, p.right, p.fwd, p.up, 0.09f, 0.09f, h, grey ? CinzaE : Madeira);
                var top = basePt + p.up * (h - 0.04f);
                // bandeirola aponta para fora do portao; a ponta sobe/desce e vai para tras com o vento
                var tip = top + p.right * sd * 0.5f + p.up * (-0.16f + 0.1f * wave) - p.fwd * (0.12f + 0.08f * Mathf.Abs(wave));
                var lo = top - p.up * 0.34f;
                int b = v.Count; var fc = grey ? Cinza : flag;
                // contorno (um pouco maior) e a bandeirola
                var cen = (top + lo + tip) / 3f;
                Add(cen + (top - cen) * 1.18f, Contorno); Add(cen + (tip - cen) * 1.18f, Contorno); Add(cen + (lo - cen) * 1.18f, Contorno);
                TriAdd(b, b + 1, b + 2);
                var bk = -p.fwd * 0.01f; b = v.Count;
                Add(top + bk, fc); Add(tip + bk, fc); Add(lo + bk, fc);
                TriAdd(b, b + 1, b + 2);
                var bk2 = p.fwd * 0.01f; b = v.Count;
                Add(top + bk2, fc); Add(tip + bk2, fc); Add(lo + bk2, fc);
                TriAdd(b, b + 1, b + 2);
            }
        }

        void Box(Vector3 ctr, Vector3 rx, Vector3 fz, Vector3 uy, float sx, float sz, float sy, Color col)
        {
            var ex = rx * sx * 0.5f; var ez = fz * sz * 0.5f; var ey = uy * sy * 0.5f;
            Vector3 P(int x, int y, int z) => ctr + ex * x + ey * y + ez * z;
            void F(Vector3 a, Vector3 b, Vector3 d, Vector3 e) { int i = v.Count; Add(a, col); Add(b, col); Add(d, col); Add(e, col); TriAdd(i, i + 1, i + 2); TriAdd(i, i + 2, i + 3); }
            F(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1));
            F(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
            F(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));
            F(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1));
            F(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1));
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var col); return col; }
    }
}
