using System;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.CameraSystem
{
    /// <summary>
    /// Rig de camera V3 (porte de js/game/camera.js, PLANO_V3 §2-3): UMA camera de perseguicao presa ao trilho que
    /// respira (close/padrao/aberto a cada 2 compassos, mola critica w=3), compositor com o Tonho no terco de baixo
    /// (ty -0,45, zona morta 0,2, molas de 0,12 s), roll pela curva (ate 7 graus) e FOV kick. Modos alternativos
    /// (front, side, top, duel, ring, qte, hero, orbit) vem das chaves dos clipes: corte seco com flash de 0,15 s ou
    /// blend continuo (via "arc" = arco alto em volta do Tonho). Procedural de proposito: nao usa Cinemachine.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera cam;
        public ClipSetSO clips;
        public GameEventsSO events;
        [Tooltip("Camada do cenario (escondida no QTE: fundo chapado).")]
        public int sceneryLayer = 8;
        public bool reduceFlash;

        struct Pose { public float back, up, fov; public Pose(float b, float u, float f) { back = b; up = u; fov = f; } }
        // POSES V4 do protoF (REV_ARTE 15): Tonho com 18-21% da altura da tela (chapeu incluido), respiracao estreita
        static Pose PoseOf(string n) => n switch { "close" => new Pose(9.0f, 2.7f, 60), "wide" => new Pose(10.9f, 3.2f, 57), _ => new Pose(10.2f, 3.0f, 58) };
        /// <summary>Fracao da altura da tela que o Tonho (2,26 u, pes ao chapeu) ocupa em cada pose da perseguicao.</summary>
        public static float PoseHeightFrac(string n) => n == "close" ? 0.21f : n == "wide" ? 0.18f : 0.195f;
        public const float TonH = 2.26f;

        sealed class W { public Vector3 pos, look; public float fov = 60, ty = -0.45f, tx, dead = 0.2f, phi = 0.3f; public bool rail, hasSubj; public Vector3 subj; public Vector3? up; public void Reset() { up = null; hasSubj = false; ty = -0.45f; tx = 0; dead = 0.2f; rail = false; phi = 0.3f; } }
        readonly W w = new(), w0 = new();
        float backX = 10.6f, backV, upX = 3.5f, upV, fovX = 60, fovV, fracX = 0.195f, fracV, lat, roll, yawC, pitchC, duelD = 10, kick, kickT;
        // REV_CAMERA: guinada do eixo da roda e meio do duelo filtrados (os atores giram 1/8 da roda em degraus de batida e a
        // investida troca os lados: a camera seguia esses saltos no mesmo quadro)
        float axYaw, axYawV, duelE, staleHoldT; bool axInit; Vector3 duelM, lastTonPos;
        bool snap;
        string lastId; double lastCutSb = -1e9;
        StageContext stage; ITrack track; SongConductor cond;
        int fullMask;
        public string CurrentMode { get; private set; }
        /// <summary>Chave de camera atual (uid do clipe, "QTE:..." ou "results"): log do CameraLogTest.</summary>
        public string CurrentKeyId => lastId;

        void Start()
        {
            if (!cam) cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 260;
            fullMask = cam.cullingMask;
        }

        void LateUpdate()
        {
            stage ??= Services.Get<StageContext>(); track ??= Services.Get<ITrack>(); cond ??= Services.Get<SongConductor>();
            if (stage == null || track == null || !track.Ready || cond == null) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (stage.mode == StageContext.Mode.Title && stage.titleOn)
            {   // titulo: plano fixo do largo (socket camera_titulo), respiracao lenta; no JOGAR o primeiro plano do clipe entra em corte
                float br = Mathf.Sin(Time.unscaledTime * 0.4f) * 0.15f;
                cam.transform.position = stage.titleCamPos + Vector3.up * br;
                cam.transform.rotation = Quaternion.LookRotation(stage.titleCamLook - cam.transform.position, Vector3.up);
                cam.fieldOfView = stage.titleCamFov; lastId = null;
                return;
            }
            double sb = stage.mode == StageContext.Mode.Title ? stage.sb : (cond.Playing ? cond.Sb : stage.sb);
            float tb = stage.tb;
            lat = LBMath.Damp(lat, stage.playerX, 0.22f, dt);
            if (stage.fovKickRequest > 0) { kickT = Mathf.Max(kickT, stage.fovKickRequest); stage.fovKickRequest = 0; }

            var (key, prev, k, id, forcedCut) = Pick(sb);
            bool changed = id != lastId;
            // REV_CAMERA 6: no quadro em que a fase vira Fight o DuelSystem ainda nao posicionou Tonho/Boi (valores velhos a
            // ~260 u, sb 104), e no pulo para a roda (JumpToFight) o fade comecava com a camera no largo velho, dentro do
            // casario: enquanto o duelo pedido tem o sujeito longe (> 60 u) e parado, segura a pose do quadro anterior (max 3 s)
            bool staleNow = changed && (key.mode == "duel" || key.mode == "ring") && lastId != null
                && Flat(stage.tonPos - cam.transform.position).magnitude > 60f && (stage.tonPos - lastTonPos).sqrMagnitude < 1e-6f;
            lastTonPos = stage.tonPos;
            if (staleNow && staleHoldT < 3f) { staleHoldT += dt; return; }
            staleHoldT = 0;
            bool fromSpecial = lastId != null && (lastId.StartsWith("QTE:") || lastId == "results");
            bool isCut = changed && (forcedCut || key.cut || lastId == null || fromSpecial);
            if (changed)
            {
                if (isCut)
                {
                    if (key.mode == "chase") { string p0 = key.poses != null && key.poses.Length > 0 ? key.poses[0] : "default"; var p = PoseOf(p0); backX = p.back; upX = p.up; fovX = p.fov; fracX = PoseHeightFrac(p0); backV = upV = fovV = fracV = 0; }
                    duelD = 10; yawC = pitchC = 0; snap = true;
                    bool rewinding = stage.mode == StageContext.Mode.Rewind || stage.mode == StageContext.Mode.CountIn;
                    if (lastId != null && !rewinding && !reduceFlash && !GameOptions.ReduceFlash) events?.RaiseCutFlash(0.15f);
                }
                lastId = id; lastCutSb = sb;
            }
            CurrentMode = key.mode;
            w.Reset(); Solve(key, sb, tb, dt, w, true);
            float steer = key.mode == "front" ? -1 : 1;
            bool blending = prev != null && k < 1;
            if (blending)
            {
                w0.Reset(); Solve(prev, sb, tb, dt, w0, false);
                float kk = LBMath.Smoother(k);
                if (key.via == "arc")
                {
                    var f = track.Sample(tb); var c = TonhoCenter();
                    float YawOf(Vector3 p) { var d = p - c; return Mathf.Atan2(Vector3.Dot(d, f.side), -Vector3.Dot(d, f.tangent)); }
                    float ElOf(Vector3 p) { var d = p - c; return Mathf.Atan2(d.y, new Vector2(Vector3.Dot(d, f.side), Vector3.Dot(d, f.tangent)).magnitude); }
                    float y0 = YawOf(w0.pos), y1 = YawOf(w.pos); int side = key.side == 0 ? 1 : key.side;
                    if (side > 0 && y0 < y1) y0 += 2 * Mathf.PI; if (side < 0 && y0 > y1) y0 -= 2 * Mathf.PI;
                    // REV_CAMERA 13: no meio do arco a lente ia para o lado da rua e entrava no casario (sb 64,6, Rua_tb042 a 0,1 u):
                    // o arco sobe mais e fecha o raio no meio, ficando dentro da largura da rua
                    float bump = Mathf.Sin(Mathf.PI * kk);
                    float yaw = Mathf.Lerp(y0, y1, kk), el = Mathf.Lerp(ElOf(w0.pos), ElOf(w.pos), kk) + bump * 0.75f;
                    float rr = Mathf.Lerp((w0.pos - c).magnitude, (w.pos - c).magnitude, kk) * (1 - 0.35f * bump);
                    w.pos = c + f.tangent * (-Mathf.Cos(yaw) * Mathf.Cos(el) * rr) + f.side * (Mathf.Sin(yaw) * Mathf.Cos(el) * rr) + Vector3.up * (Mathf.Sin(el) * rr);
                    steer = Mathf.Cos(yaw) < 0 ? -1 : 1;
                }
                else w.pos = Vector3.Lerp(w0.pos, w.pos, kk);
                w.look = Vector3.Lerp(w0.look, w.look, kk); w.fov = Mathf.Lerp(w0.fov, w.fov, kk); w.ty = Mathf.Lerp(w0.ty, w.ty, kk);
                if (!w.hasSubj && w0.hasSubj) { w.hasSubj = true; w.subj = w0.subj; }
            }
            // Rodada 5: plano de tensao por cima do modo do clipe (o Feel escreve tensionCamK; 0 com REDUZIR MOVIMENTO e nos focos)
            float tck = stage.tensionCamK;
            if (tck > 0.001f && !stage.focusActive && !stage.inFight && stage.mode != StageContext.Mode.Rewind && stage.mode != StageContext.Mode.CountIn && stage.mode != StageContext.Mode.Results)
            {
                wT.Reset(); TensionPose(tb, wT);
                float kk = LBMath.Smoother(Mathf.Clamp01(tck));
                // camera do clipe na FRENTE do Tonho (corre, tunel): o blend atravessaria o Tonho; entra e sai em corte seco
                if (Vector3.Dot(w.pos - TonhoCenter(), stage.playerFwd) > 0) kk = tck >= 0.5f ? 1 : 0;
                w.pos = Vector3.Lerp(w.pos, wT.pos, kk); w.look = Vector3.Lerp(w.look, wT.look, kk); w.fov = Mathf.Lerp(w.fov, wT.fov, kk);
                w.ty = Mathf.Lerp(w.ty, wT.ty, kk); w.tx = Mathf.Lerp(w.tx, wT.tx, kk); w.dead = Mathf.Lerp(w.dead, wT.dead, kk);
                if (!w.hasSubj) { w.hasSubj = true; w.subj = wT.subj; }
                if (kk > 0.5f) { w.rail = false; w.up = null; }
                CurrentMode = "tensao";
            }
            stage.steerSign = steer;
            kick = LBMath.Damp(kick, kickT, 0.03f, dt); kickT = LBMath.Damp(kickT, 0, 0.4f, dt);
            float shakeK = GameOptions.ReduceShake ? 0.25f : 1f;   // opcao REDUZIR TREMIDA: kick de FOV e roll a 1/4
            float fov = w.fov + (w.rail ? kick : kick * 0.3f) * shakeK;
            roll = LBMath.Damp(roll, w.rail && !blending ? RailRoll(tb) * (steer < 0 ? -0.5f : 1) : 0, 0.3f, dt);
            cam.cullingMask = key.mode == "qte" ? fullMask & ~(1 << sceneryLayer) : fullMask;
            Apply(fov, roll * shakeK, dt);
            LensGuard();
            snap = false;
        }

        // REV_CAMERA 11: guarda da lente. Na camera de frente (tunel/corre) a lente anda na pista a frente do Tonho e atravessa
        // os varais e obstaculos antes dele (sb 49,9 e 53,9: as bandeirinhas do varal entravam por tras da lente e enchiam a metade de baixo da tela); na garupa passa pelas fitas.
        // Adereco pequeno (caixa < lensPropMax) a menos de lensGuardR da lente nao e desenhado nesse quadro.
        [Tooltip("Distancia (u) da lente abaixo da qual um adereco pequeno some no quadro.")]
        public float lensGuardR = 2.5f;
        [Tooltip("Tamanho maximo (diagonal da caixa, u) do que a guarda esconde: blocos de cenario e o povo assado ficam de fora.")]
        public float lensPropMax = 14f;
        readonly System.Collections.Generic.List<Renderer> lensCand = new(), lensHidden = new();
        float lensScanT = -99;
        void LensGuard()
        {
            var p = cam.transform.position;
            foreach (var r in lensHidden) if (r) r.forceRenderingOff = false;
            lensHidden.Clear();
            if (lensGuardR <= 0) return;
            if (Time.unscaledTime - lensScanT > 0.5f)
            {   // candidatos a ate 30 u (reconta a cada 0,5 s)
                lensScanT = Time.unscaledTime; lensCand.Clear();
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var b = r.bounds; if (b.size.magnitude > lensPropMax || b.SqrDistance(p) > 900) continue;
                    if (IsActor(r.transform)) continue;
                    lensCand.Add(r);
                }
            }
            float r2 = lensGuardR * lensGuardR;
            foreach (var r in lensCand)
            {
                if (!r || !r.enabled || r.forceRenderingOff) continue;
                if (r.bounds.SqrDistance(p) < r2) { r.forceRenderingOff = true; lensHidden.Add(r); }
            }
        }
        static bool IsActor(Transform t)
        {
            for (int i = 0; t != null && i < 8; t = t.parent, i++) { var n = t.name; if (n.StartsWith("Tonho") || n.StartsWith("Boi") || n.StartsWith("Zefa") || n.StartsWith("Mascarado") || n.StartsWith("Tecla")) return true; }
            return false;
        }

        (CameraKey key, CameraKey prev, float k, string id, bool cut) Pick(double sb)
        {
            if (stage.mode == StageContext.Mode.Results)
                return (new CameraKey { mode = "results", cut = true, b = sb }, null, 1, "results", true);
            if (stage.focusActive)
            {
                var q = new CameraKey { mode = "qte", cut = true, b = stage.focusBar };
                return (q, null, 1, "QTE:" + stage.focusId, true);
            }
            double sbK = sb;
            if (!double.IsNaN(stage.rewindTargetSb) && (stage.mode == StageContext.Mode.Rewind || stage.mode == StageContext.Mode.CountIn)) sbK = Math.Max(sb, stage.rewindTargetSb - 0.01);
            var r = clips ? clips.CamAt(sbK) : (null, null, 1);
            var key = r.key ?? new CameraKey { mode = "chase", b = 0 };
            float k = r.k; bool cut = false;
            // REV_CAMERA 3: chave sem corte e sem blend trocava a pose num quadro (sb 16: o balanco de 15 graus do cortejo
            // entrava em cos(0) = 2,6 u de lado). Mesmo modo: blend implicito de 2 batidas; modo diferente: corte de verdade.
            if (r.key != null && r.prev != null && !key.cut && key.blend <= 0)
            {
                if (r.prev.mode == key.mode) k = Mathf.Clamp01((float)((sbK - key.b) / AutoBlendSb));
                else cut = true;
            }
            // a briga sempre em duelo; a corrida nunca em duelo (fatia pula da rua para a roda). So chaves de corrida viram duelo:
            // no 352 a chave do Levanta (orbit) entrava como duelo por 1 quadro (dois flashes e uma pose errada)
            bool runKey = key.mode == "chase" || key.mode == "front" || key.mode == "side" || key.mode == "top";
            if (stage.inFight && runKey) key = new CameraKey { mode = "duel", b = sb, cut = true, yaw = 0.55f, elev = 0.3f, fov = 40, drift = 0.012f, flip = true, uid = "duel_fatia" };
            if (!stage.inFight && (key.mode == "duel" || key.mode == "ring")) key = new CameraKey { mode = "chase", b = sb, cut = true, uid = "chase_fatia" };
            return (key, r.prev, k, key.uid ?? key.mode + key.b, cut);
        }

        const float AutoBlendSb = 2f;

        /// <summary>Guinada do eixo da roda filtrada (mola critica), igual a menos de 180 graus: a investida troca os lados
        /// (eixo + PI) e a camera fica do lado em que estava; os degraus de 22,5 graus por frase viram um giro suave.</summary>
        float AxisYaw(float dt, bool live)
        {
            var u = stage.fightAxis; float raw = Mathf.Atan2(u.x, u.z);
            if (!live) return axInit ? axYaw : raw;
            if (snap || !axInit) { axYaw = raw; axYawV = 0; axInit = true; return axYaw; }
            float d = Mathf.DeltaAngle(axYaw * Mathf.Rad2Deg, raw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            if (d > Mathf.PI / 2) d -= Mathf.PI; else if (d < -Mathf.PI / 2) d += Mathf.PI;
            return LBMath.Critical(ref axYaw, ref axYawV, axYaw + d, axisW, dt);
        }
        [Tooltip("Frequencia (rad/s) da mola da guinada do eixo da roda (duelo e ciranda).")]
        public float axisW = 7f;

        // REV_CAMERA 14: na Ciranda o Tonho da passos de ~0,6 u num quadro quando troca o sentido no anel (sb 264, 280,5, 282,5);
        // a mira do plano de cima segue um Tonho amortecido (0,08 s)
        Vector3 ringTon; bool ringTonInit;
        Vector3 RingTon(float dt, bool live)
        {
            if (!live) return ringTonInit ? ringTon : stage.tonPos;
            ringTon = snap || !ringTonInit ? stage.tonPos : LBMath.Damp(ringTon, stage.tonPos, 0.08f, dt); ringTonInit = true;
            return ringTon;
        }

        // ------------------------------------------------------------ Rodada 5: plano de tensao
        readonly W wT = new();
        struct Shot { public float back, side, h, fov0, fov1, mix, lookUp; public Shot(float b, float s, float hh, float f0, float f1, float m, float lu) { back = b; side = s; h = hh; fov0 = f0; fov1 = f1; mix = m; lookUp = lu; } }
        /// <summary>Por plano (StageContext.tensionShot): 0 banco, 1 mascarado, 2 platibanda, 3 cesto. Baixo e perto, atras e de lado do Tonho,
        /// olhando entre ele e o alvo; o push-in fecha o recuo 20% e o FOV de fov0 a fov1 ao longo da contagem.</summary>
        static readonly Shot[] Shots =
        {
            new(5.5f, 1.6f, 1.0f, 48, 40, 0.5f, 0.6f),
            new(5.0f, 1.8f, 1.2f, 44, 36, 0.55f, 1.3f),
            new(6.0f, 2.0f, 0.8f, 52, 44, 0.5f, 0.9f),
            new(5.5f, 1.8f, 1.0f, 50, 42, 0.35f, 1.8f),
        };
        [Tooltip("Rodada 5: limite lateral (u, a partir do meio da pista) da camera de tensao: fica dentro da rua.")]
        public float tensionLatMax = 3.1f;

        void TensionPose(float tb, W o)
        {
            var f = track.Sample(tb); var feet = stage.playerPos; var c = TonhoCenter();
            var P = Shots[Mathf.Clamp(stage.tensionShot, 0, Shots.Length - 1)];
            float push = Mathf.Clamp01(stage.tensionPush), s = stage.tensionSide >= 0 ? 1 : -1;
            float back = P.back * Mathf.Lerp(1, 0.8f, push);
            var tan = new Vector3(f.tangent.x, 0, f.tangent.z).normalized; if (tan.sqrMagnitude < 1e-4f) tan = Vector3.forward;
            float latNow = Vector3.Dot(feet - f.pos, f.side);
            float lat = Mathf.Clamp(latNow + s * P.side, -tensionLatMax, tensionLatMax);
            var p = f.pos - tan * back + f.side * lat; p.y = feet.y + P.h;
            o.pos = p;
            o.look = Vector3.Lerp(c + Vector3.up * 0.1f, stage.tensionTarget + Vector3.up * P.lookUp, P.mix);
            o.fov = Mathf.Lerp(P.fov0, P.fov1, push);
            o.subj = c; o.hasSubj = true; o.ty = -0.25f; o.tx = -s * 0.12f; o.dead = 0.16f; o.rail = false;
        }

        Vector3 TonhoCenter() => stage.playerPos + Vector3.up * (1.1f - stage.jumpY * 0.7f);

        float RailRoll(float tb)
        {
            var a = track.Sample(tb).tangent; var b = track.Sample(tb + 2.5f).tangent;
            float d = Vector3.SignedAngle(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z), Vector3.up);   // + = vira a direita
            return -Mathf.Clamp(d * 0.25f, -7, 7);
        }

        static float Arr(float a, float b, float k) => float.IsNaN(b) ? a : Mathf.Lerp(a, b, k);
        static Vector3 YawDir(float yaw) => new(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));   // angulo do protoF (destro) -> Unity

        void Solve(CameraKey key, double sb, float tb, float dt, W o, bool live)
        {
            switch (key.mode)
            {
                case "front": Front(key, sb, tb, o); break;
                case "side": { var f = track.Sample(tb); var s = TonhoCenter(); float d = key.dir == 0 ? 1 : key.dir; o.pos = s + f.side * d * CameraKey.Or(key.dist, 8) + f.tangent * key.lead + Vector3.up * CameraKey.Or(key.h, 1.5f); o.look = s + f.tangent * key.lead; o.fov = CameraKey.Or(key.fov, 30); o.subj = s; o.hasSubj = true; o.ty = -0.3f; o.tx = -0.2f; o.dead = 0.15f; break; }
                case "top": { var f = track.Sample(tb); var s = TonhoCenter(); o.pos = s - f.tangent * 1.5f + Vector3.up * CameraKey.Or(key.h, 20); o.look = s + f.tangent * 2; o.up = f.tangent; o.fov = CameraKey.Or(key.fov, 38); break; }
                case "duel": Duel(key, sb, dt, o, live); break;
                case "ring": { var c = stage.fightCenter; float a = AxisYaw(dt, live) + key.ringStep * Mathf.Deg2Rad * (float)(sb - key.b) / 2, e = CameraKey.Or(key.elev, 1.1f), h = CameraKey.Or(key.h, 15); o.pos = c + YawDir(a) * (Mathf.Cos(e) * h) + Vector3.up * (Mathf.Sin(e) * h); o.look = Vector3.Lerp(c + Vector3.up * 0.4f, RingTon(dt, live) + Vector3.up * 0.9f, 0.45f); o.fov = CameraKey.Or(key.fov, 50); break; }   // V4 lookTon 0,45: o Tonho maior, o Boi no quadro
                case "qte": Qte(o); break;
                case "hero":
                    {
                        var P = Subject(key); float k = Mathf.Clamp01((float)((sb - key.b) / Math.Max(1, (double.IsNaN(key.bEnd) ? key.b + 8 : key.bEnd) - key.b)));
                        float baseY = string.IsNullOrEmpty(key.center) ? Mathf.Atan2(-stage.playerFwd.z, stage.playerFwd.x) : ArenaYaw();
                        float yaw = baseY + CameraKey.Or(key.yaw, 0), d = (CameraKey.Or(key.dist, 6) + Mathf.Lerp(key.dolly0, key.dolly1, k)) * ArenaK(key);
                        o.pos = InRoda(key, P + YawDir(yaw) * d + Vector3.up * Mathf.Max(CameraKey.Or(key.h, 0.5f) + 0.12f, string.IsNullOrEmpty(key.center) ? -9 : 0.35f));   // contra-plongee rente ao chao, sem entrar nele
                        o.look = P + Vector3.up * CameraKey.Or(key.look, 1.2f); o.fov = Arr(CameraKey.Or(key.fov, 34), key.fov2, k);   // REV_CAMERA 1: estas duas tinham caido no comentario (84a8b44) e o hero olhava para (0,0,0)
                        break;
                    }
                case "orbit":
                    {
                        var P = Subject(key); float k = Mathf.Clamp01((float)(sb - key.b) / 2);
                        float baseY = string.IsNullOrEmpty(key.center) ? Mathf.Atan2(-stage.playerFwd.z, stage.playerFwd.x) : ArenaYaw();
                        float yaw = baseY + (key.yawRate != 0 ? key.yawRate * (float)(sb - key.b) : Arr(CameraKey.Or(key.yaw, 0), key.yaw2, k));
                        o.pos = InRoda(key, P + YawDir(yaw) * (CameraKey.Or(key.dist, 8) * ArenaK(key)) + Vector3.up * CameraKey.Or(key.h, 1.5f)); o.look = P + Vector3.up * CameraKey.Or(key.look, 1); o.fov = Arr(CameraKey.Or(key.fov, 40), key.fov2, k);
                        break;
                    }
                case "results":
                    {   // resultado: de frente para o Tonho (com o Estandarte fincado atras), ele na metade direita do quadro;
                        // o painel do resultado ocupa a esquerda
                        var P = stage.tonPos; var f = stage.fightCenter - P; f.y = 0;
                        f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                        var side = Vector3.Cross(Vector3.up, f).normalized;
                        // em diagonal (o Boi fica entre o Tonho e o centro: de frente a camera cairia dentro dele)
                        o.pos = P + (f * 0.6f + side * 0.8f).normalized * 5.6f + Vector3.up * 1.6f;
                        var vf = P - o.pos; vf.y = 0; var right = Vector3.Cross(Vector3.up, vf.normalized).normalized;
                        o.look = P + Vector3.up * 1.4f - right * 1.1f;
                        o.fov = 42;
                        break;
                    }
                case "ride":
                    {   // protoF camera.js ride (V4): atras do Boi na propria roda, por dentro e acima, olhando o arco a frente
                        if (!stage.rideOn) goto case "orbit";
                        var C = stage.fightCenter; C.y = stage.ridePos.y;
                        float k = Mathf.Clamp01((float)((sb - key.b) / Math.Max(1, (double.IsNaN(key.bEnd) ? key.b + 32 : key.bEnd) - key.b)));
                        var rp = stage.ridePos; var rel = rp - C; rel.y = 0;
                        float rr = Mathf.Max(2.6f, rel.magnitude);
                        // o ponto do arco 0,7 rad a frente, no sentido da garupa
                        var aheadDir = Quaternion.AngleAxis(40f, Vector3.up) * rel.normalized;
                        if (Vector3.Dot(aheadDir * rr + C - rp, stage.rideFwd) < 0) aheadDir = Quaternion.AngleAxis(-40f, Vector3.up) * rel.normalized;
                        var pos = rp - stage.rideFwd * (CameraKey.Or(key.dist, 8.5f) * 1.2f) + Vector3.up * Mathf.Lerp(CameraKey.Or(key.h, 2.6f), CameraKey.Or(key.h1, 3.0f), k) * 1.2f;
                        var toC = C - pos; toC.y = 0; float dC = Mathf.Max(0.01f, toC.magnitude); pos += toC * (Mathf.Min(2.6f * 1.33f, dC * 0.5f) / dC);
                        var ahead = C + aheadDir * rr + Vector3.up * 1.2f;
                        o.pos = InRoda(key, pos); o.look = Vector3.Lerp(ahead, rp + Vector3.up * 1.2f, 0.35f); o.fov = CameraKey.Or(key.fov, 54);
                        break;
                    }
                default: Chase(key, sb, tb, dt, o, live); break;
            }
        }

        // centro dos modos de roda (protoF camera.js subject): boi | arena | tonho (padrao: o jogador)
        Vector3 Subject(CameraKey key) => key.center switch
        {
            "boi" => stage.boiPos, "arena" => stage.fightCenter, "tonho" => stage.tonPos, _ => stage.playerPos,
        };
        float ArenaYaw() => Mathf.Atan2(-stage.fightAxis.z, stage.fightAxis.x) + Mathf.PI;   // de frente para o eixo da roda: o Tonho no lado de la
        // a camera da roda fica por dentro dos postes e do povo (povo a partir de 13,6 u do centro)
        public float rodaCamMaxR = 10.5f;
        Vector3 InRoda(CameraKey key, Vector3 p)
        {
            if (string.IsNullOrEmpty(key.center) && key.mode != "ride") return p;
            var c = stage.fightCenter; var d = new Vector2(p.x - c.x, p.z - c.z);
            if (d.magnitude > rodaCamMaxR) { d = d.normalized * rodaCamMaxR; p.x = c.x + d.x; p.z = c.z + d.y; }
            return p;
        }
        static float ArenaK(CameraKey key) => string.IsNullOrEmpty(key.center) ? 1 : 1.33f;   // a roda da Unity e 1,33x a do protoF

        void Chase(CameraKey key, double sb, float tb, float dt, W o, bool live)
        {
            var poses = key.poses != null && key.poses.Length > 0 ? key.poses : new[] { "default" };
            int idx = (int)Math.Floor(Math.Max(0, sb - key.b) / 4 + 1e-6) % poses.Length;
            var P = PoseOf(poses[idx]);
            float back = P.back * LadeiraPull(key), up = P.up * LadeiraPull(key), fov = P.fov, frac = PoseHeightFrac(poses[idx]);
            if (!float.IsNaN(key.craneB0) && sb >= key.craneB0) { float n = Mathf.Min((float)(sb - key.craneB0) / 2, (key.craneB1 - key.craneB0) / 2); up += key.craneStep * back * (Mathf.Floor(n) + LBMath.Smooth((n % 1) * 4)); }
            // REV_CAMERA 2: a fracao da altura tambem passa pela mola (sem ela a distancia D pulava ~0,7 u a cada 4 batidas na troca de pose)
            if (live) { back = LBMath.Critical(ref backX, ref backV, back, 3, dt); up = LBMath.Critical(ref upX, ref upV, up, 3, dt); fov = LBMath.Critical(ref fovX, ref fovV, fov, 3, dt); frac = LBMath.Critical(ref fracX, ref fracV, frac, 3, dt); }
            else { back = backX; up = upX; fov = fovX; frac = fracX; }
            float sway = key.swayDeg != 0 ? key.swayDeg * Mathf.Deg2Rad * Mathf.Cos(2 * Mathf.PI * (float)(sb - key.b) / Mathf.Max(1, key.swayBeats)) : 0;
            float l = lat * 0.25f;
            // o "back" do protoF e em batidas de pista (back/4): a distancia em metros muda com a velocidade da pista (telhados
            // corre mais e o Tonho encolhia para ~9%). Aqui o recuo e corrigido para a distancia que da 'frac' da altura com este FOV.
            float D = TonH / (2 * frac * Mathf.Tan(fov * Mathf.Deg2Rad / 2));
            float horiz = Mathf.Sqrt(Mathf.Max(1, D * D - (up - 1.1f) * (up - 1.1f)));
            var t0 = track.Sample(tb); float tbBack = back / 4;
            var a = track.Sample(tb - tbBack); float d0 = Vector3.Distance(Flat(a.pos), Flat(t0.pos));
            if (d0 > 0.1f) { tbBack *= horiz / d0; a = track.Sample(tb - tbBack); }
            o.pos = a.pos + a.side * (l + Mathf.Sin(sway) * back) + Vector3.up * up;
            var b = track.Sample(tb + 3); o.look = b.pos + b.side * l + Vector3.up * 0.8f;
            o.fov = fov; o.subj = TonhoCenter(); o.hasSubj = true; o.ty = -0.45f; o.tx = 0; o.dead = 0.2f; o.rail = true; o.phi = Mathf.Atan2(up, back);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        // ladeira: camera mais perto para o Tonho ler com 48-56 px de corpo (~22-28% da altura com o chapeu) na rua (ARTE REV d/#15);
        // o MIRANTE parte de poses mais abertas, entao fecha mais. O Boi segue visivel a frente
        public float correPull = 0.78f, mirantePull = 0.68f;
        float LadeiraPull(CameraKey key) => key.clipId == "corre" ? correPull : key.clipId == "mirante" ? mirantePull : 1f;

        void Front(CameraKey key, double sb, float tb, W o)
        {
            float dist = CameraKey.Or(key.dist, 8.5f) * LadeiraPull(key), h = CameraKey.Or(key.h, 1) * LadeiraPull(key);
            float sway = key.swayDeg != 0 ? key.swayDeg * Mathf.Deg2Rad * Mathf.Cos(2 * Mathf.PI * (float)(sb - key.b) / Mathf.Max(1, key.swayBeats)) : 0;
            float bob = key.bob != 0 ? key.bob * Mathf.Sin(Mathf.PI * (float)sb) : 0;
            var a = track.Sample(tb + dist / 4);
            o.pos = a.pos + a.side * (lat * 0.25f + Mathf.Sin(sway) * dist) + Vector3.up * (h + bob);
            var s = TonhoCenter(); o.look = s - a.tangent * 2;
            o.fov = CameraKey.Or(key.fov, 52); o.subj = s; o.hasSubj = true; o.ty = CameraKey.Or(key.ty, -0.4f); o.dead = 0.25f; o.rail = true;
        }

        // Boi 1,35x (Sizes.Boi, d812792): altura, raio e folga do Boi escalam juntos (a cabeca saia pelo topo no duelo da Roda A)
        const float BoiK = Sizes.Boi;
        static readonly (int boi, int s, float h)[] DuelPts = { (0, -1, 0), (0, 1, 2.4f), (1, -1, 0), (1, 1, 0), (1, -1, 2.6f * BoiK), (1, 1, 2.6f * BoiK), (0, 1, 0), (0, -1, 2.4f) };

        // DUELO (porte fiel do camera.js V4 do protoF): two-shot 3/4 com deriva e flip; os DOIS inteiros com margem
        // (Boi raio 2,6, Tonho 0,8), distancia minima 9 u (6 na CHAMA/RESPONDE, que fecha em FOV 32), o Boi nunca tapa o Tonho
        // (guinada desliza +-0,15 rad para o lado livre), mola assimetrica (abre rapido, fecha devagar)
        float duelOcc;
        void Duel(CameraKey key, double sb, float dt, W o, bool live)
        {
            var C = stage.fightCenter; var u = stage.fightAxis;
            float rel = (float)Math.Max(0, sb - key.b);
            // LARGO DO BOI (na rua, sem roda de povo): plano aberto como os outros, quase no eixo da rua para as casas fecharem
            // o fundo, camera baixa e sem a subida do raio da roda (que virava plongee torto)
            bool largo = key.clipId == "boi";
            float yaw = AxisYaw(dt, live) + (largo ? largoYaw : CameraKey.Or(key.yaw, 0)) + key.drift * rel;
            if (key.flip) { int n = Mathf.FloorToInt(rel / 16); float r = rel % 16; yaw += Mathf.PI * (n + LBMath.Smoother(Mathf.Clamp01((r - 14) / 2))); }
            float fov = CameraKey.Or(key.fov, 40), e = largo ? largoElev : CameraKey.Or(key.elev, 0.3f);
            float tk = 0;
            if (!double.IsNaN(stage.fightPhrase0) && sb >= stage.fightPhrase0)
            {
                float prl = (float)((sb - stage.fightPhrase0) % 16);
                tk = LBMath.Smoother(Mathf.Clamp01((prl - 3.25f) / 0.75f)) * (1 - LBMath.Smoother(Mathf.Clamp01((prl - 12) / 0.75f)));
            }
            fov = Mathf.Lerp(fov, 32, tk); float mW = Mathf.Lerp(0.72f, 0.9f, tk), mH = Mathf.Lerp(0.75f, 0.92f, tk), dMin = Mathf.Lerp(9, 6, tk);
            Vector3 bp = stage.boiPos, tp = stage.tonPos;
            var M = (tp + bp) * 0.5f; M.y = C.y;
            if (live) { duelM = snap ? M : LBMath.Damp(duelM, M, 0.12f, dt); }   // REV_CAMERA 4: o fim da investida movia o meio 3,4 u num quadro
            if (duelM != Vector3.zero) M = duelM;
            float dd0 = duelD > 0 ? duelD : 10;
            bool Occluded(float yw)
            {
                var cp = M + YawDir(yw) * (Mathf.Cos(e) * dd0);
                Vector2 t = new(tp.x - cp.x, tp.z - cp.z), b = new(bp.x - cp.x, bp.z - cp.z); float dT = t.magnitude, dB = b.magnitude;
                if (dB >= dT || dB < 0.5f) return false;
                float ang = Mathf.Acos(Mathf.Clamp(Vector2.Dot(t, b) / (dT * dB), -1, 1));
                return ang < Mathf.Asin(Mathf.Min(1, 2.4f * BoiK / dB)) + 0.6f * Mathf.Asin(Mathf.Min(1, 0.5f / dT));
            }
            float want = 0;
            if (Occluded(yaw)) for (int k = 1; k <= 8; k++) { float of = 0.15f * k; if (!Occluded(yaw + of)) { want = of; break; } if (!Occluded(yaw - of)) { want = -of; break; } }
            if (live) duelOcc = snap ? want : LBMath.Damp(duelOcc, want, 0.35f, dt);
            yaw += duelOcc;
            float th = Mathf.Tan(fov * Mathf.Deg2Rad / 2), tw = th * cam.aspect;
            var dir = YawDir(yaw) * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e);
            bool Fit(float d)
            {
                var cp = M + Vector3.up * 1.0f + dir * d;
                var fw = (M + Vector3.up * 1.15f - cp).normalized; var rt = Vector3.Cross(Vector3.up, fw).normalized; var up = Vector3.Cross(fw, rt);
                // os dois no plano medio: quem esta mais perto da lente nao pode ficar muito maior que o outro (depois do giro
                // de 180 graus da frase o de perto estourava no canto: Boi enorme ou Tonho cortado)
                float zT = Vector3.Dot(tp - cp, fw), zB = Vector3.Dot(bp - cp, fw);
                float near = Mathf.Min(zT - 0.5f, zB - 2.0f * BoiK), far = Mathf.Max(zT, zB);   // a ponta mais perto (o corpo do Boi tem 2,6 u) contra o centro do mais longe
                if (near / Mathf.Max(0.01f, far) < duelDepthRatio) return false;
                foreach (var p in DuelPts)
                {
                    var bse = p.boi == 1 ? bp : tp; float R0 = p.boi == 1 ? 2.6f * BoiK : 0.8f;
                    var q = new Vector3(bse.x, M.y + p.h, bse.z) + rt * (R0 * p.s) - cp;
                    float z = Vector3.Dot(q, fw); if (z < 1) return false;
                    if (Mathf.Abs(Vector3.Dot(q, rt) / z) > tw * mW || Mathf.Abs(Vector3.Dot(q, up) / z) > th * mH) return false;
                }
                return true;
            }
            float dd = dMin; while (dd < 34 && !Fit(dd)) dd += 0.5f;
            if (live) duelD = snap ? dd : LBMath.Damp(duelD, dd, dd > duelD ? 0.25f : 0.9f, dt);
            // o povo da roda comeca a 13,6 u do centro: quando a camera passa do raio, sobe um pouco (o resto e a regra de perto da lente do povo)
            // REV_CAMERA 5: a subida era em degraus de 0,05 rad (0,5-1 u num quadro, indo e voltando na borda do raio): agora
            // passos de 0,005 rad e mola; no maximo +0,15 rad (mais que isso vira plongee e perde o povo)
            float eAdd = 0;
            if (!largo) for (eAdd = 0; eAdd < 0.15f; eAdd += 0.005f)
            {
                var dd2 = YawDir(yaw) * Mathf.Cos(e + eAdd) + Vector3.up * Mathf.Sin(e + eAdd);
                if (Flat(M + Vector3.up * 1.0f + dd2 * duelD - C).magnitude <= duelMaxR) break;
            }
            if (live) duelE = snap ? eAdd : LBMath.Damp(duelE, eAdd, 0.2f, dt);
            e += duelE; dir = YawDir(yaw) * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e);
            var pos = M + Vector3.up * 1.0f + dir * duelD;
            o.pos = pos; o.look = M + Vector3.up * 1.15f; o.fov = fov; o.phi = e;
        }
        [Tooltip("Raio maximo (no chao) da camera do duelo a partir do centro da roda: povo a 13,6 u menos 4,6 u de folga.")]
        public float duelMaxR = 9.0f;
        [Tooltip("Largo do Boi (sb 100-124): desvio da guinada a partir do eixo da rua e elevacao (rad).")]
        public float largoYaw = 0.3f, largoElev = 0.2f;
        [Tooltip("Razao minima entre as distancias (perto/longe) de Tonho e Boi ate a camera do duelo: ambos no plano medio.")]
        public float duelDepthRatio = 0.66f;

        void Qte(W o)
        {
            bool two = stage.focusWhere == "fight" || stage.inFight;
            const float fov = 30; float th = Mathf.Tan(fov * Mathf.Deg2Rad / 2);
            Vector3 C, n;
            if (two) { C = stage.fightCenter; n = new Vector3(stage.fightAxis.z, 0, -stage.fightAxis.x); }
            else { var f = track.Sample(stage.tb); C = TonhoCenter() - Vector3.up * 1.1f; n = -f.side; }
            float sep = two ? Vector3.Distance(stage.tonPos, stage.boiPos) : 0;
            float d = Mathf.Max((sep / 2 + 1.6f) / (th * cam.aspect), (two ? 3.9f : 2.9f) / th);
            o.pos = C + n * d + Vector3.up * 1.25f; o.look = C + Vector3.up * (two ? 1.25f : 1.05f); o.fov = fov; o.phi = 0.05f;
        }

        [Tooltip("Limite (u) do empurrao do JUICE (stage.feelOffset).")]
        public float feelOffsetMax = 0.35f;

        void Apply(float fov, float rollDeg, float dt)
        {
            var t = cam.transform;
            t.position = w.pos;
            var fwd = w.look - w.pos; if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            t.rotation = Quaternion.LookRotation(fwd, w.up ?? Vector3.up);
            cam.fieldOfView = fov;
            if (w.hasSubj)
            {
                var v = t.InverseTransformPoint(w.subj);
                float zf = Mathf.Max(0.5f, v.z), tv = Mathf.Tan(fov * Mathf.Deg2Rad / 2), thz = tv * cam.aspect;
                float ay = Mathf.Atan2(v.y, zf), ax = Mathf.Atan2(v.x, zf);
                float pT = ay - Mathf.Atan(w.ty * tv);
                float nx = Mathf.Tan(ax) / thz, yT = 0;
                if (nx > w.tx + w.dead) yT = ax - Mathf.Atan((w.tx + w.dead) * thz); else if (nx < w.tx - w.dead) yT = ax - Mathf.Atan((w.tx - w.dead) * thz);
                if (snap) { pitchC = pT; yawC = yT; } else { pitchC = LBMath.Damp(pitchC, pT, 0.12f, dt); yawC = LBMath.Damp(yawC, yT, 0.12f, dt); }
                t.Rotate(0, yawC * Mathf.Rad2Deg, 0, Space.Self);
                t.Rotate(-pitchC * Mathf.Rad2Deg, 0, 0, Space.Self);
            }
            else if (snap) { pitchC = 0; yawC = 0; }
            else
            {   // REV_CAMERA 7: sem sujeito o ajuste volta a zero pela mola (zerar no quadro estalava o giro no fim de um blend)
                pitchC = LBMath.Damp(pitchC, 0, 0.12f, dt); yawC = LBMath.Damp(yawC, 0, 0.12f, dt);
                t.Rotate(0, yawC * Mathf.Rad2Deg, 0, Space.Self); t.Rotate(-pitchC * Mathf.Rad2Deg, 0, 0, Space.Self);
            }
            if (Mathf.Abs(rollDeg) > 1e-4f) t.Rotate(0, 0, rollDeg, Space.Self);
            // JUICE: empurrao aditivo de camera (stage.feelOffset), somado por ultimo, limitado e zerado com REDUZIR TREMIDA
            if (!GameOptions.ReduceShake) { var fo = Vector3.ClampMagnitude(stage.feelOffset, feelOffsetMax); if (fo.sqrMagnitude > 1e-10f) t.position += fo; }
        }
    }
}
