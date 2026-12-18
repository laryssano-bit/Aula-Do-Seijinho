using System.Collections;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor.Media;
#endif

// Grava a Game view em MP4 (H.264 + som do jogo) com o MediaEncoder do editor.
// Time.captureFramerate deixa o tempo do jogo andar 1/fps por quadro: o vídeo
// sai liso mesmo se o editor renderizar devagar. Só funciona no editor.
// Sem janela (Unity em -batchmode) não há Game view: aí a Main Camera é
// renderizada direto numa textura (sem a UI de tela).
[DefaultExecutionOrder(2000)]
public class TrailerRecorder : MonoBehaviour
{
    [Header("Vídeo")]
    public int largura = 1920;
    public int altura = 1080;
    public int fps = 30;

    public bool Gravando
    {
        get
        {
#if UNITY_EDITOR
            return encoder != null;
#else
            return false;
#endif
        }
    }

#if UNITY_EDITOR
    private MediaEncoder encoder;
    private Texture2D quadro;
    private RenderTexture intermediaria;
    private bool comSom;
    private int canais = 2;
    private bool semJanela;
    private RenderTexture cena;

    private void OnEnable()
    {
        Time.captureFramerate = fps;
        quadro = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
        intermediaria = new RenderTexture(largura, altura, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        canais = Canais(AudioSettings.speakerMode);
        comSom = AudioRenderer.Start();
        if (!comSom)
        {
            Debug.LogWarning("[Trailer] AudioRenderer não iniciou: os vídeos sairão sem o som do jogo.");
        }

        if (Mathf.Abs((float)Screen.width / Screen.height - (float)largura / altura) > 0.02f)
        {
            Debug.LogWarning($"[Trailer] A Game view está em {Screen.width}x{Screen.height}; use 16:9 (1920x1080) para não esticar a imagem.");
        }

        semJanela = Application.isBatchMode;
        if (semJanela)
        {
            cena = new RenderTexture(largura, altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cena.antiAliasing = 1;
        }
        else
        {
            StartCoroutine(Capturar());
        }
    }

    // Modo sem janela: grava no fim do LateUpdate (depois da TrailerCamera).
    private void LateUpdate()
    {
        if (semJanela)
        {
            GravarQuadro();
        }
    }

    private void OnDisable()
    {
        Parar();
        if (comSom)
        {
            AudioRenderer.Stop();
            comSom = false;
        }

        Time.captureFramerate = 0;
        if (quadro != null) Destroy(quadro);
        if (intermediaria != null) intermediaria.Release();
        if (cena != null) cena.Release();
    }

    public void Iniciar(string caminho)
    {
        Parar();
        var video = new VideoTrackAttributes
        {
            frameRate = new MediaRational(fps),
            width = (uint)largura,
            height = (uint)altura,
            includeAlpha = false,
            bitRateMode = UnityEditor.VideoBitrateMode.High
        };
        var som = new AudioTrackAttributes
        {
            sampleRate = new MediaRational(AudioSettings.outputSampleRate),
            channelCount = 2,
            language = "pt"
        };
        encoder = new MediaEncoder(caminho, video, som);
        Debug.Log($"[Trailer] Gravando {caminho}");
    }

    public void Parar()
    {
        if (encoder != null)
        {
            encoder.Dispose();
            encoder = null;
        }
    }

    private IEnumerator Capturar()
    {
        var fimDoQuadro = new WaitForEndOfFrame();
        while (true)
        {
            yield return fimDoQuadro;
            GravarQuadro();
        }
    }

    private void GravarQuadro()
    {
        // O som é renderizado todo quadro (mesmo sem gravar) para não acumular.
        NativeArray<float> amostras = default;
        int n = comSom ? AudioRenderer.GetSampleCountForCaptureFrame() : 0;
        if (n > 0)
        {
            amostras = new NativeArray<float>(n * canais, Allocator.Temp);
            AudioRenderer.Render(amostras);
        }

        if (encoder != null)
        {
            RenderTexture origem = intermediaria;
            if (semJanela)
            {
                RenderizarCamera();
                origem = cena;
            }
            else
            {
                Texture2D tela = ScreenCapture.CaptureScreenshotAsTexture();
                Graphics.Blit(tela, intermediaria);
                Destroy(tela);
            }

            RenderTexture anterior = RenderTexture.active;
            RenderTexture.active = origem;
            quadro.ReadPixels(new Rect(0, 0, largura, altura), 0, 0, false);
            RenderTexture.active = anterior;
            encoder.AddFrame(quadro);

            int porCanal = n;
            var estereo = new NativeArray<float>(Mathf.Max(1, porCanal) * 2, Allocator.Temp);
            for (int i = 0; i < porCanal; i++)
            {
                float e = amostras[i * canais];
                estereo[i * 2] = e;
                estereo[i * 2 + 1] = canais > 1 ? amostras[i * canais + 1] : e;
            }

            if (porCanal > 0)
            {
                encoder.AddSamples(estereo);
            }

            estereo.Dispose();
        }

        if (amostras.IsCreated)
        {
            amostras.Dispose();
        }
    }

    private void RenderizarCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        cam.aspect = (float)largura / altura;
        var pedido = new RenderPipeline.StandardRequest { destination = cena };
        if (RenderPipeline.SupportsRenderRequest(cam, pedido))
        {
            RenderPipeline.SubmitRenderRequest(cam, pedido);
        }
        else
        {
            RenderTexture alvo = cam.targetTexture;
            cam.targetTexture = cena;
            cam.Render();
            cam.targetTexture = alvo;
        }
    }

    private static int Canais(AudioSpeakerMode modo)
    {
        switch (modo)
        {
            case AudioSpeakerMode.Mono: return 1;
            case AudioSpeakerMode.Quad: return 4;
            case AudioSpeakerMode.Surround: return 5;
            case AudioSpeakerMode.Mode5point1: return 6;
            case AudioSpeakerMode.Mode7point1: return 8;
            default: return 2;
        }
    }
#else
    public void Iniciar(string caminho) { }
    public void Parar() { }
#endif
}
