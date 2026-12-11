using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// Corpo de um ator (Tonho, Boi): squash/stretch com pe preso (escala do no "Modelo", pivo no pe), recuo (posicao
    /// local do "Modelo") e brilho de impacto (_Emission do PSX Char por MaterialPropertyBlock, 2 quadros).
    /// O ActorRig so escreve no "Modelo" no BuildModel; a pose vem dos ossos abaixo dele, entao nada colide.
    /// </summary>
    public sealed class ActorFeel
    {
        public const float SqFreq = 9f, SqDamp = 0.35f, RecFreq = 6f, RecDamp = 0.5f;
        readonly string rootName;
        Transform root, model, frente; float lookAt;
        Vector3 baseScale = Vector3.one, basePos;
        Spring sq; Spring3 rec; int flashN; float flashAmp; float lastEm = -1;
        Renderer[] rends; float[] baseEm; MaterialPropertyBlock mpb;
        static readonly int EmId = Shader.PropertyToID("_Emission");

        /// <summary>Ganho do squash: os clipes assados ja amassam no contato (ANIMADOR), entao o nosso fica por cima e pequeno.</summary>
        public float gain = 1;
        /// <summary>Rodada 5: pose segurada (soma ao squash; &lt; 0 = agachado de antecipacao na contagem da tensao). Zera no Reset.</summary>
        public float hold;
        public ActorFeel(string rootName, float gain = 1) { this.rootName = rootName; this.gain = gain; }

        public Transform Root { get { Find(); return root; } }
        public float Squash => sq.x;
        public Vector3 Recoil => rec.x;

        void Find()
        {
            if (model || Time.unscaledTime < lookAt) return;
            lookAt = Time.unscaledTime + 1f;
            var go = GameObject.Find(rootName); if (!go) return;
            var m = go.transform.Find("Visual/Frente/Modelo"); if (!m) return;
            root = go.transform; model = m; frente = m.parent;
            baseScale = m.localScale; basePos = m.localPosition;
            rends = m.GetComponentsInChildren<Renderer>(true); mpb ??= new MaterialPropertyBlock(); lastEm = -1;
            baseEm = new float[rends.Length];
            for (int i = 0; i < rends.Length; i++) { var sm = rends[i] ? rends[i].sharedMaterial : null; baseEm[i] = sm && sm.HasProperty(EmId) ? sm.GetFloat(EmId) : 0; }
        }

        /// <summary>amp &gt; 0 estica (sobe), &lt; 0 amassa. ~0,04 fita, 0,08 BOM, 0,14 ESPELHO.</summary>
        public void Pulse(float amp) { Find(); sq.Kick(amp * gain, SqFreq); }

        /// <summary>Recuo em direcao de mundo (u).</summary>
        public void Push(Vector3 worldDir, float amount)
        {
            Find(); if (!frente || amount <= 0 || worldDir.sqrMagnitude < 1e-6f) return;
            var local = frente.InverseTransformVector(worldDir.normalized * amount);   // divide pela escala da Frente (Boi 1,x)
            local.y = 0; rec.Kick(local, RecFreq);
        }

        public void Flash(float amp) { if (amp <= 0) return; Find(); flashN = 1; flashAmp = amp; }

        public void Reset() { sq = default; rec = default; flashN = 0; hold = 0; Write(1); }

        public void Step(float dt, float motionK)
        {
            Find(); if (!model) return;
            sq.Step(dt, SqFreq, SqDamp); rec.Step(dt, RecFreq, RecDamp);
            Write(motionK);
        }

        void Write(float motionK)
        {
            if (!model) return;
            float s = Mathf.Clamp(sq.x + hold, -0.3f, 0.3f) * motionK;
            s = Mathf.Round(s * 48f) / 48f;   // degrau PSX (nada de seno liso)
            model.localScale = Vector3.Scale(baseScale, new Vector3(1 - s * 0.5f, 1 + s, 1 - s * 0.5f));
            model.localPosition = basePos + rec.x * motionK;
            float em = flashN > 0 ? flashAmp : 0f; if (flashN > 0) flashN--;   // SPEC_UI_GAME §6/§10: branco de 1 quadro (contado em quadros), so na silhueta
            if (!Mathf.Approximately(em, lastEm) && rends != null)
            {
                lastEm = em;
                for (int i = 0; i < rends.Length; i++) SetEm(i, em);
            }
        }

        public void Restore()
        {
            if (!model) return;
            model.localScale = baseScale; model.localPosition = basePos;
            if (rends != null && lastEm > 0) for (int i = 0; i < rends.Length; i++) SetEm(i, 0);
            lastEm = 0;
        }

        // brilho somado ao _Emission do proprio material (nao apaga o brilho que o material ja tem)
        void SetEm(int i, float em)
        {
            var r = rends[i]; if (!r) return;
            r.GetPropertyBlock(mpb); mpb.SetFloat(EmId, baseEm[i] + em); r.SetPropertyBlock(mpb);
        }
    }
}
