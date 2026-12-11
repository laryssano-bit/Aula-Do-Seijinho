using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Chave escondida no labirinto. Modelo simples feito por código (argola,
// haste e dentes dourados), girando e flutuando com um brilho fraco. O Bip
// pega ao encostar: QuestFlags.HasMazeKey fica verdadeiro, o jogo salva e um
// aviso aparece na tela. O portão no fim do labirinto (PatioGate com requisito
// ChaveDoLabirinto) só abre com ela.
// Criada pelo menu Bip_project > Labirinto > Criar Labirinto antes da Forja.
public class MazeKey : MonoBehaviour
{
    public float pickupRadius = 1.3f;
    public float spinSpeed = 90f;
    public float bobHeight = 0.15f;
    public Color keyColor = new Color(1f, 0.78f, 0.25f);

    private Transform modelo;
    private Vector3 basePos;
    private bool pega;

    private static Material material;

    private void Start()
    {
        // Jogo continuado com a chave já pega: some.
        if (QuestFlags.HasMazeKey)
        {
            gameObject.SetActive(false);
            return;
        }

        MontarModelo();
    }

    private void Update()
    {
        if (pega || modelo == null)
        {
            return;
        }

        modelo.localPosition = basePos + Vector3.up * (Mathf.Sin(Time.time * 2f) * bobHeight);
        modelo.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        Transform bip = BipLocator.FindRoot();
        if (bip == null)
        {
            return;
        }

        Vector3 d = bip.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude <= pickupRadius * pickupRadius && Mathf.Abs(bip.position.y - transform.position.y) < 2.5f)
        {
            Pegar(bip);
        }
    }

    private void Pegar(Transform bip)
    {
        pega = true;
        QuestFlags.HasMazeKey = true;
        GameSave.Save(bip);
        Debug.Log("Bip encontrou a chave do labirinto.", this);
        Aviso.Mostrar("CHAVE DO LABIRINTO ENCONTRADA\n<size=26>O portão no fim do labirinto já pode ser aberto</size>");
        StartCoroutine(Sumir());
    }

    private IEnumerator Sumir()
    {
        Vector3 escala = modelo.localScale;
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            float k = t / 0.4f;
            modelo.localScale = escala * (1f - k);
            modelo.localPosition += Vector3.up * (Time.deltaTime * 3f);
            yield return null;
        }

        gameObject.SetActive(false);
    }

    private void MontarModelo()
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader != null ? shader : Shader.Find("Standard"));
            material.color = keyColor;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.9f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.75f);
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", keyColor * 0.6f);
        }

        modelo = new GameObject("Chave_Modelo").transform;
        modelo.SetParent(transform, false);
        basePos = Vector3.up * 0.9f;
        modelo.localPosition = basePos;

        // Argola: disco achatado, de pé.
        Peca(PrimitiveType.Cylinder, new Vector3(0f, 0.32f, 0f), new Vector3(0.36f, 0.03f, 0.36f), Quaternion.Euler(90f, 0f, 0f));
        // Haste.
        Peca(PrimitiveType.Cube, new Vector3(0f, -0.08f, 0f), new Vector3(0.08f, 0.6f, 0.06f), Quaternion.identity);
        // Dentes.
        Peca(PrimitiveType.Cube, new Vector3(0.09f, -0.3f, 0f), new Vector3(0.12f, 0.06f, 0.06f), Quaternion.identity);
        Peca(PrimitiveType.Cube, new Vector3(0.07f, -0.18f, 0f), new Vector3(0.08f, 0.05f, 0.06f), Quaternion.identity);

        // Brilho fraco: dá para achar olhando com atenção, mas não de longe.
        Light luz = modelo.gameObject.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = keyColor;
        luz.range = 3.5f;
        luz.intensity = 1.5f;
        luz.shadows = LightShadows.None;
    }

    private void Peca(PrimitiveType tipo, Vector3 pos, Vector3 escala, Quaternion rot)
    {
        GameObject p = GameObject.CreatePrimitive(tipo);
        Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(modelo, false);
        p.transform.localPosition = pos;
        p.transform.localRotation = rot;
        p.transform.localScale = escala;
        Renderer r = p.GetComponent<Renderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Aviso rápido no centro-alto da tela.
    private class Aviso : MonoBehaviour
    {
        private CanvasGroup grupo;
        private float ate;

        public static void Mostrar(string texto)
        {
            GameObject obj = new GameObject("Aviso_Chave", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            Canvas canvas = obj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject t = new GameObject("Texto", typeof(RectTransform), typeof(Text), typeof(Outline));
            t.transform.SetParent(obj.transform, false);
            RectTransform r = (RectTransform)t.transform;
            r.anchorMin = new Vector2(0.5f, 1f);
            r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -150f);
            r.sizeDelta = new Vector2(1200f, 140f);
            Text txt = t.GetComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 40;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(1f, 0.85f, 0.35f);
            txt.supportRichText = true;
            txt.raycastTarget = false;
            txt.text = texto;
            t.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);

            Aviso aviso = obj.AddComponent<Aviso>();
            aviso.grupo = obj.GetComponent<CanvasGroup>();
            aviso.grupo.blocksRaycasts = false;
            aviso.ate = Time.time + 3.5f;
        }

        private void Update()
        {
            float resta = ate - Time.time;
            grupo.alpha = Mathf.Clamp01(resta / 0.6f);
            if (resta <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }
}
