using UnityEngine;

// Cristal de treino do Pulso de Luz, ao lado do portão do pátio.
// Só o Pulso o ativa (o projétil chama TryStun em quem implementa IStunnable;
// o golpe corpo a corpo não, porque o cristal não tem Health).
// Depois de "hitsRequired" acertos, marca QuestFlags.PulseTutorialDone e o
// PatioGate abre.
public class PulseTrainingTarget : MonoBehaviour, IStunnable
{
    public int hitsRequired = 3;
    [Tooltip("Parte que brilha e gira (o cristal). Vazio = este objeto.")]
    public Transform crystal;
    public Color idleColor = new Color(0.15f, 0.35f, 0.5f);
    public Color chargedColor = new Color(0.4f, 0.95f, 1f);
    public float spinSpeed = 45f;

    public int Hits { get; private set; }
    public bool Done => QuestFlags.PulseTutorialDone;

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private float flashUntil;
    private Vector3 crystalRestPosition;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        if (crystal == null)
        {
            crystal = transform;
        }

        crystalRestPosition = crystal.localPosition;
        renderers = crystal.GetComponentsInChildren<Renderer>(true);
        block = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (Done)
        {
            Hits = hitsRequired;
        }

        AtualizarCor();
    }

    public void TryStun()
    {
        if (Done || !QuestFlags.HasLightPulse)
        {
            return;
        }

        Hits = Mathf.Min(hitsRequired, Hits + 1);
        flashUntil = Time.time + 0.25f;
        Debug.Log($"Cristal de treino: {Hits}/{hitsRequired} acertos com o Pulso de Luz.", this);

        if (Hits >= hitsRequired)
        {
            QuestFlags.PulseTutorialDone = true;
            Debug.Log("Tutorial do Pulso de Luz concluído: o portão do pátio vai abrir.", this);
            Transform bip = BipLocator.FindRoot();
            if (bip != null)
            {
                GameSave.Save(bip); // o portão continua aberto ao Continuar
            }
        }
    }

    private void Update()
    {
        if (crystal != transform || spinSpeed != 0f)
        {
            crystal.Rotate(Vector3.up, spinSpeed * (Done ? 3f : 1f) * Time.deltaTime, Space.World);
            crystal.localPosition = crystalRestPosition + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.08f);
        }

        AtualizarCor();
    }

    private void AtualizarCor()
    {
        float progresso = hitsRequired > 0 ? (float)Hits / hitsRequired : 1f;
        Color cor = Color.Lerp(idleColor, chargedColor, progresso);
        float brilho = Time.time < flashUntil ? 6f : Mathf.Lerp(0.6f, 3f, progresso);
        if (!Done)
        {
            brilho *= 0.85f + Mathf.Sin(Time.time * 3f) * 0.15f; // pulsa chamando atenção
        }

        foreach (Renderer r in renderers)
        {
            if (r == null)
            {
                continue;
            }

            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, cor);
            block.SetColor(ColorId, cor);
            block.SetColor(EmissionId, cor * brilho);
            r.SetPropertyBlock(block);
        }
    }
}
