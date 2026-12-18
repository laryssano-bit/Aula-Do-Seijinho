using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menu de pausa da cena do jogo (montado pelo BetaSetup): Continuar, Menu
// inicial e Sair. Esc / Start abre e fecha; B (controle) também fecha.
// Não abre em diálogo, cutscene, morte do Bip, vitória ou derrota.
// Com ele na cena, o PauseMenuHud (pausa antiga) não é criado.
// O cursor: solta aqui ao pausar; quem prende ao continuar é o PlayerCameraFollow.
public class PauseMenu : MonoBehaviour
{
    [Header("Referências")]
    public GameObject panel;
    public Button continueButton;
    public Button menuButton;
    public Button quitButton;

    [Header("Cena do menu")]
    public string menuScene = "MainMenu";

    public static bool Paused { get; private set; }

    private readonly List<Behaviour> desligados = new List<Behaviour>();
    private DialogueCinematic cenaDoDialogo;
    private bool ocupado; // fechando ou trocando de cena

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        Paused = false;
    }

    private void Awake()
    {
        if (panel == null || continueButton == null || menuButton == null || quitButton == null)
        {
            Debug.LogError("PauseMenu incompleto: rode BipRPG > Beta > Criar Menu de Pausa.", this);
            enabled = false;
            return;
        }

        continueButton.onClick.AddListener(Resume);
        menuButton.onClick.AddListener(GoToMenu);
        quitButton.onClick.AddListener(QuitGame);
        panel.SetActive(false);
    }

    private void OnDestroy()
    {
        // Nunca deixa o jogo parado se a cena for trocada com a pausa aberta.
        if (Paused)
        {
            Time.timeScale = 1f;
            Paused = false;
        }
    }

    private void Update()
    {
        if (ocupado)
        {
            return;
        }

        bool alternar = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                        (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        if (!Paused)
        {
            if (alternar && PodePausar())
            {
                Pause();
            }

            return;
        }

        if (alternar || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))
        {
            Resume();
            return;
        }

        // Clicar fora tira a seleção: teclado e controle voltam ao Continuar.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
             (Gamepad.current != null && Gamepad.current.dpad.ReadValue() != Vector2.zero)))
        {
            EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
        }
    }

    private bool PodePausar()
    {
        if (Time.timeScale <= 0f || GameOverScreen.Showing || VictoryScreen.Showing ||
            BossIntroCinematic.Playing || BipAwakening.Playing)
        {
            return false;
        }

        if (DialogueUI.Instance != null)
        {
            if (DialogueUI.Instance.Busy)
            {
                return false;
            }

            // A câmera ainda está voltando da conversa.
            if (cenaDoDialogo == null)
            {
                cenaDoDialogo = DialogueUI.Instance.GetComponent<DialogueCinematic>();
            }

            if (cenaDoDialogo != null && cenaDoDialogo.Playing)
            {
                return false;
            }
        }

        // Bip caído: a tela de derrota já está a caminho.
        Health vida = BipLocator.FindHealth();
        return vida == null || vida.Current > 0;
    }

    public void Pause()
    {
        if (Paused || ocupado)
        {
            return;
        }

        Paused = true;
        Time.timeScale = 0f;
        DesligarControles();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        panel.SetActive(true);
        Selecionar(continueButton);
    }

    public void Resume()
    {
        if (Paused && !ocupado)
        {
            StartCoroutine(Continuar());
        }
    }

    // Espera um quadro para o botão que fechou a pausa não virar pulo ou ataque.
    private IEnumerator Continuar()
    {
        ocupado = true;
        Selecionar(null);
        panel.SetActive(false);
        yield return null;

        ReligarControles();
        Time.timeScale = 1f;
        Paused = false;
        ocupado = false;
    }

    // Salva (com o Bip vivo) e volta ao menu: o CONTINUAR de lá retoma daqui.
    public void GoToMenu()
    {
        if (ocupado)
        {
            return;
        }

        ocupado = true;
        Transform bip = BipLocator.FindRoot();
        Health vida = BipLocator.FindHealth(bip);
        if (bip != null && (vida == null || vida.Current > 0))
        {
            GameSave.Save(bip);
        }

        Time.timeScale = 1f;
        Paused = false;
        SceneManager.LoadScene(menuScene);
    }

    public void QuitGame()
    {
        if (!ocupado)
        {
            MainMenu.CloseGame();
        }
    }

    private void DesligarControles()
    {
        desligados.Clear();
        Transform bip = BipLocator.FindRoot();
        if (bip == null)
        {
            return;
        }

        foreach (Behaviour b in bip.GetComponentsInChildren<Behaviour>(true))
        {
            if (b.enabled && (b is PlayerMovement || b is PlayerAimCombat))
            {
                b.enabled = false;
                desligados.Add(b);
            }
        }
    }

    // Só religa o que a pausa desligou.
    private void ReligarControles()
    {
        foreach (Behaviour b in desligados)
        {
            if (b != null)
            {
                b.enabled = true;
            }
        }

        desligados.Clear();
    }

    private static void Selecionar(Selectable alvo)
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            if (alvo != null)
            {
                EventSystem.current.SetSelectedGameObject(alvo.gameObject);
            }
        }
    }
}
