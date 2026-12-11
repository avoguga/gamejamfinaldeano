using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// Empurrao direcional e zoom de punho ("art of screenshake": impulso com direcao, ataque rapido, volta amortecida,
    /// nada de ruido aleatorio). O CameraRig escreve posicao/FOV absolutos no LateUpdate (ordem 500); o FeelDirector
    /// (ordem 600) soma o deslocamento depois dele e o desfaz no inicio do quadro seguinte se ninguem reescreveu.
    /// Assim o estado do rig nunca muda. MotionK = 0 (REDUZIR TREMIDA) zera tudo.
    /// </summary>
    public sealed class FeelCamera
    {
        public const float Freq = 7f, Damp = 0.45f, MaxOffset = 0.35f, MaxPunch = 10f;
        Spring3 off;
        float punchDeg, punchT = 99, punchHold, punchRel;
        // o que foi aplicado neste quadro (para desfazer)
        Camera applied; Vector3 appliedPos, appliedDelta; float appliedFov, appliedFovDelta;

        public Vector3 Offset => off.x;
        public float FovDelta { get; private set; }

        public void Impulse(Vector3 worldDir, float amount)
        {
            if (amount <= 0 || worldDir.sqrMagnitude < 1e-6f) return;
            off.Kick(worldDir.normalized * amount, Freq);
        }

        public void ImpulseScreen(Vector2 dir, float px)
        {
            var cam = Camera.main; if (!cam || px <= 0) return;
            // u de mundo por pixel do RT (270 linhas) na distancia tipica do Tonho (~10 u)
            float upp = 2f * 10f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 270f;
            Impulse(cam.transform.right * dir.x + cam.transform.up * dir.y, px * upp);
        }

        public void Punch(float deg, float hold, float release)
        {
            if (deg <= 0) return;
            float cur = Envelope();
            if (cur * punchDeg > deg) return;   // um punho maior ainda tocando manda
            punchDeg = Mathf.Min(MaxPunch, deg); punchT = 0; punchHold = Mathf.Max(0, hold); punchRel = Mathf.Max(0.05f, release);
        }

        float Envelope()
        {
            const float atk = 0.035f;   // 2 quadros
            if (punchT < atk) return punchT / atk;
            float t = punchT - atk;
            if (t < punchHold) return 1;
            t -= punchHold; if (t >= punchRel) return 0;
            float k = t / punchRel; return 1 - k * k * (3 - 2 * k);
        }

        public void Reset() { off = default; punchT = 99; FovDelta = 0; }

        public void Step(float dt)
        {
            off.Step(dt, Freq, Damp);
            if (off.x.magnitude > MaxOffset) off.x = off.x.normalized * MaxOffset;
            punchT += dt;
            FovDelta = -punchDeg * Envelope();
        }

        /// <summary>Desfaz o que foi aplicado no quadro anterior, se a camera ainda esta onde deixamos (ninguem reescreveu).</summary>
        public void Undo()
        {
            if (!applied) return;
            var t = applied.transform;
            if ((t.position - appliedPos).sqrMagnitude < 1e-10f) t.position -= appliedDelta;
            if (Mathf.Abs(applied.fieldOfView - appliedFov) < 1e-4f) applied.fieldOfView -= appliedFovDelta;
            applied = null;
        }

        public void Apply(Camera cam, float motionK)
        {
            applied = null;
            if (!cam || motionK <= 0) return;
            var d = off.x * motionK; float fd = FovDelta * motionK;
            if (d.sqrMagnitude < 1e-10f && Mathf.Abs(fd) < 1e-4f) return;
            float f0 = cam.fieldOfView, f1 = Mathf.Clamp(f0 + fd, 10, 120);
            cam.transform.position += d; cam.fieldOfView = f1;
            applied = cam; appliedPos = cam.transform.position; appliedDelta = d; appliedFov = f1; appliedFovDelta = f1 - f0;
        }
    }
}
