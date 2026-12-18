using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// "Jogador automático" do modo trailer: cria um gamepad virtual e aperta os
// botões dele. Assim o jogo roda de verdade (movimento, golpe, Pulso, dash),
// sem nenhum atalho nos scripts do Bip.
[DefaultExecutionOrder(-1000)]
public class TrailerPilot : MonoBehaviour
{
    public enum Botao { Golpe, Pulso, Dash, Pulo, Interagir }

    [Header("Controle virtual")]
    [Tooltip("Quadros que cada botão fica apertado.")]
    public int quadrosApertado = 3;
    [Tooltip("Quadros soltos antes de poder apertar de novo.")]
    public int quadrosSolto = 2;

    // Analógico esquerdo (x = lado, y = frente) e botão de correr.
    public Vector2 Analogico { get; set; }
    public bool Correr { get; set; }

    private Gamepad pad;
    private InputAction pulso;
    private readonly int[] apertado = new int[5];
    private readonly int[] solto = new int[5];
    private InputSettings.BackgroundBehavior fundoAntes;
    private InputSettings.EditorInputBehaviorInPlayMode editorAntes;

    private void OnEnable()
    {
        // O controle virtual vale mesmo sem foco na Game view (ou sem janela, em -batchmode).
        fundoAntes = InputSystem.settings.backgroundBehavior;
        editorAntes = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        pad = InputSystem.AddDevice<Gamepad>("BipTrailerPad");
        RedirecionarPulso();
    }

    private void OnDisable()
    {
        if (pad != null && pad.added)
        {
            InputSystem.RemoveDevice(pad);
        }

        pad = null;
        InputSystem.settings.backgroundBehavior = fundoAntes;
        InputSystem.settings.editorInputBehaviorInPlayMode = editorAntes;
        if (pulso != null)
        {
            pulso.RemoveAllBindingOverrides();
        }
    }

    // O Pulso só tem teclado (Q) e mouse; o editor ignora teclado sem foco na
    // Game view. Só durante o trailer, o clique do mouse vira o gatilho direito
    // do gamepad (override em memória, não altera o asset de input).
    private void RedirecionarPulso()
    {
        pulso = InputSystem.actions != null ? InputSystem.actions.FindAction("Pulse") : null;
        if (pulso == null)
        {
            Debug.LogWarning("[Trailer] Ação Pulse não encontrada: o Bip não vai disparar o Pulso.");
            return;
        }

        for (int i = 0; i < pulso.bindings.Count; i++)
        {
            if (pulso.bindings[i].path == "<Mouse>/leftButton")
            {
                pulso.ApplyBindingOverride(i, "<Gamepad>/rightTrigger");
                return;
            }
        }

        if (pulso.bindings.Count > 0)
        {
            pulso.ApplyBindingOverride(pulso.bindings.Count - 1, "<Gamepad>/rightTrigger");
        }
    }

    public void Apertar(Botao botao)
    {
        int i = (int)botao;
        if (apertado[i] == 0 && solto[i] == 0)
        {
            apertado[i] = Mathf.Max(1, quadrosApertado);
        }
    }

    public void Soltar()
    {
        Analogico = Vector2.zero;
        Correr = false;
    }

    // Anda na direção do mundo, convertida para o analógico pela câmera atual
    // (o PlayerMovement anda relativo à câmera).
    public void MoverNaDirecao(Vector3 direcao, bool correr = false)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 frente = cam.transform.forward;
        frente.y = 0f;
        frente.Normalize();
        Vector3 direita = cam.transform.right;
        direita.y = 0f;
        direita.Normalize();
        direcao.y = 0f;
        if (direcao.sqrMagnitude > 1f)
        {
            direcao.Normalize();
        }

        Analogico = new Vector2(Vector3.Dot(direcao, direita), Vector3.Dot(direcao, frente));
        Correr = correr;
    }

    private bool Ativo(Botao botao)
    {
        return apertado[(int)botao] > 0;
    }

    private void Update()
    {
        if (pad == null)
        {
            return;
        }

        GamepadState estado = new GamepadState
        {
            leftStick = Vector2.ClampMagnitude(Analogico, 1f),
            rightTrigger = Ativo(Botao.Pulso) ? 1f : 0f
        };

        if (Correr) estado = estado.WithButton(GamepadButton.LeftStick);
        if (Ativo(Botao.Golpe)) estado = estado.WithButton(GamepadButton.West);
        if (Ativo(Botao.Dash)) estado = estado.WithButton(GamepadButton.RightShoulder);
        if (Ativo(Botao.Pulo)) estado = estado.WithButton(GamepadButton.South);
        if (Ativo(Botao.Interagir)) estado = estado.WithButton(GamepadButton.North);

        InputSystem.QueueStateEvent(pad, estado);
        pad.MakeCurrent();

        for (int i = 0; i < apertado.Length; i++)
        {
            if (apertado[i] > 0)
            {
                apertado[i]--;
                if (apertado[i] == 0)
                {
                    solto[i] = Mathf.Max(1, quadrosSolto);
                }
            }
            else if (solto[i] > 0)
            {
                solto[i]--;
            }
        }
    }
}
