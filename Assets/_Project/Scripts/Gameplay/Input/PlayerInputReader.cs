using System;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Le o Input System (acoes do projeto: LevantaBoi_Input) e entrega cada aperto com o timestamp do evento
    /// (InputAction.CallbackContext.time, tempo real), que o maestro converte para o relogio ouvido.
    /// Acoes: "golpe", "ginga", "L"/"R" (seta como botao, na briga). Direcao continua em Steer.
    /// </summary>
    [DefaultExecutionOrder(-800)]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        public float Steer { get; private set; }
        public bool GolpeHeld { get; private set; }
        public event Action<string, double> Pressed;
        public event Action<string, double> Released;
        public event Action Pause, Calibrate, Skip;

        InputAction dir, pular, golpe, pausar, calibrar, pularTrecho;
        int lastDirSign;

        void Awake()
        {
            Services.Register(this);
            if (actions == null) actions = InputSystem.actions;
            if (actions == null) { Debug.LogError("[Input] sem InputActionAsset"); return; }
            var run = actions.FindActionMap("Corrida", true);
            var sys = actions.FindActionMap("Sistema", true);
            dir = run.FindAction("Direcao", true); pular = run.FindAction("Pular", true); golpe = run.FindAction("Golpe", true);
            pausar = sys.FindAction("Pausar", true); calibrar = sys.FindAction("Calibrar", true); pularTrecho = sys.FindAction("PularTrecho", true);
        }

        void OnEnable()
        {
            if (dir == null) return;
            pular.performed += OnPular; golpe.performed += OnGolpe; golpe.canceled += OnGolpeUp;
            pausar.performed += _ => Pause?.Invoke(); calibrar.performed += _ => Calibrate?.Invoke(); pularTrecho.performed += _ => Skip?.Invoke();
            actions.FindActionMap("Corrida").Enable(); actions.FindActionMap("Sistema").Enable();
        }

        void OnDisable()
        {
            if (dir == null) return;
            pular.performed -= OnPular; golpe.performed -= OnGolpe; golpe.canceled -= OnGolpeUp;
        }

        void OnDestroy() => Services.Unregister(this);

        // Espaco esta em Pular E Golpe (botao unico contextual): a mesma tecla no mesmo instante conta uma vez so
        double lastBtnTime = -1; InputControl lastBtnControl;
        bool Dup(InputAction.CallbackContext c)
        {
            bool d = c.control == lastBtnControl && System.Math.Abs(c.time - lastBtnTime) < 0.01;
            lastBtnTime = c.time; lastBtnControl = c.control; return d;
        }
        void OnPular(InputAction.CallbackContext c) { if (!Dup(c)) Pressed?.Invoke("ginga", c.time); }
        void OnGolpe(InputAction.CallbackContext c) { GolpeHeld = true; if (!Dup(c)) Pressed?.Invoke("golpe", c.time); }
        void OnGolpeUp(InputAction.CallbackContext c) { GolpeHeld = false; Released?.Invoke("golpe", c.time); }

        void Update()
        {
            if (dir == null) return;
            Steer = Mathf.Clamp(dir.ReadValue<float>(), -1, 1);
            int sg = Steer > 0.5f ? 1 : Steer < -0.5f ? -1 : 0;
            if (sg != 0 && sg != lastDirSign) Pressed?.Invoke(sg > 0 ? "R" : "L", Time.realtimeSinceStartupAsDouble);
            lastDirSign = sg;
            GolpeHeld = golpe.IsPressed();
        }
    }
}
