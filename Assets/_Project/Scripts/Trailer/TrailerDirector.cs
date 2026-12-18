using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Modo trailer: só existe quando o menu "Bip_project > Trailer > Gravar
// Gameplay do Trailer" dá Play. Joga sozinho uma sequência de planos (Vila,
// Lumen, treino, Pátio, Labirinto, Forja e luta com o Imperador) e grava cada
// um em Trailer/Gameplay/NN_nome.mp4. O Bip não leva dano durante a gravação.
public class TrailerDirector : MonoBehaviour
{
    public const string FlagSessao = "bip.trailer.gravar";
    public const string PastaPadrao = "Trailer/Gameplay";
    public const string CenaDoJogo = "SampleScene";

    [Header("Saída")]
    [Tooltip("Pasta relativa à raiz do projeto.")]
    public string pastaDeSaida = PastaPadrao;

    [Header("Tempos (segundos de vídeo)")]
    public float aquecimento = 2f;
    public float assentar = 0.6f;

    private const float Q = 1f / 30f; // um quadro do vídeo

    private Transform bip;
    private Health vidaBip;
    private PlayerCameraFollow follow;
    private TrailerPilot piloto;
    private TrailerCamera cine;
    private TrailerRecorder gravador;
    private Camera cam;
    private float alturaBip = 1.2f;
    private int numero;
    private readonly Dictionary<Transform, Renderer[]> renderers = new Dictionary<Transform, Renderer[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
#if UNITY_EDITOR
        if (!UnityEditor.SessionState.GetBool(FlagSessao, false) || FindAnyObjectByType<TrailerDirector>() != null)
        {
            return;
        }

        // Pula o treinamento obrigatório (painel e barreira) da Vila.
        QuestFlags.VillageTutorialDone = true;
        new GameObject("TrailerDirector").AddComponent<TrailerDirector>();
#endif
    }

    private void Start()
    {
        DontDestroyOnLoad(gameObject);
        StartCoroutine(Roteiro());
    }

    private void OnDestroy()
    {
        if (gravador != null) gravador.Parar();
    }

    // ---------------- roteiro ----------------

    private IEnumerator Roteiro()
    {
        yield return null;
        // O Play do projeto começa no menu principal: vai direto para o jogo.
        if (BipLocator.FindRoot() == null)
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(CenaDoJogo);
            for (int i = 0; i < 300 && BipLocator.FindRoot() == null; i++)
            {
                yield return null;
            }

            yield return null;
        }

        bip = BipLocator.FindRoot();
        cam = Camera.main;
        if (bip == null || cam == null)
        {
            Debug.LogError("[Trailer] Não achei o Bip ou a Main Camera. Abra a SampleScene e tente de novo.");
            yield break;
        }

        vidaBip = BipLocator.FindHealth(bip);
        follow = cam.GetComponent<PlayerCameraFollow>();
        cine = cam.gameObject.AddComponent<TrailerCamera>();
        piloto = gameObject.AddComponent<TrailerPilot>();
        gravador = gameObject.AddComponent<TrailerRecorder>();
        alturaBip = Mathf.Max(0.5f, Limites(bip).size.y);
        Directory.CreateDirectory(Pasta());
        Debug.Log($"[Trailer] Começando. Vídeos em: {Pasta()}");

        yield return Esperar(aquecimento);

        yield return Plano("vila", 9f, PrepararVila, Vila);
        yield return Plano("lumen", 30f, PrepararLumen, Lumen);
        QuestFlags.HasLightPulse = true; // garante o Pulso mesmo se o diálogo falhar
        yield return Plano("cristal", 9f, PrepararCristal, Cristal);
        yield return Plano("boneco", 9f, PrepararBoneco, Boneco);
        yield return Plano("patio_corrida", 8f, PrepararPatioCorrida, PatioCorrida);
        yield return Plano("patio_luta", 14f, PrepararPatioLuta, PatioLuta);
        yield return Plano("labirinto", 8f, PrepararLabirinto, Labirinto);
        yield return Plano("forja_chefe_desperta", 30f, PrepararForja, ForjaIntro);
        yield return Plano("chefe_luta", 24f, () => chefe != null, ChefeLuta);
        yield return Plano("chefe_derrota", 20f, () => chefe != null, ChefeDerrota);

        Debug.Log($"[Trailer] Pronto! {numero} vídeos em {Pasta()}");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#endif
    }

    // Prepara (teleporte, flags), espera a câmera assentar e grava a ação.
    // Um erro num plano não trava os outros: o limite de tempo encerra o plano.
    private IEnumerator Plano(string nome, float limite, System.Func<bool> preparar, System.Func<IEnumerator> acao)
    {
        Limpar();
        bool ok;
        try
        {
            ok = preparar();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            ok = false;
        }

        if (!ok)
        {
            Debug.LogWarning($"[Trailer] Plano '{nome}' pulado (faltou algo na cena).");
            yield break;
        }

        yield return Esperar(assentar);
        numero++;
        gravador.Iniciar(Path.Combine(Pasta(), $"{numero:00}_{nome}.mp4"));
        bool fim = false;
        Coroutine c = StartCoroutine(Executar(acao(), () => fim = true));
        for (float t = 0f; !fim && t < limite; t += Q)
        {
            ManterBipInvencivel();
            yield return null;
        }

        if (!fim)
        {
            StopCoroutine(c);
        }

        gravador.Parar();
        Limpar();
    }

    private static IEnumerator Executar(IEnumerator acao, System.Action aoTerminar)
    {
        yield return acao;
        aoTerminar();
    }

    private void Limpar()
    {
        if (piloto != null) piloto.Soltar();
        if (cine != null) cine.Plano = null;
        if (follow != null) follow.overShoulder = true;
        ManterBipInvencivel();
    }

    private void ManterBipInvencivel()
    {
        if (vidaBip != null)
        {
            vidaBip.damageMultiplier = 0f; // o dash mexe em "invulnerable"; isto ele não mexe
        }
    }

    // ---------------- 1. Vila: Bip corre até o Lumen (câmera lateral) ----------------

    private Transform lumen;
    private Vector3 alvoVila;

    private bool PrepararVila()
    {
        Interactable npc = FindAnyObjectByType<Interactable>();
        lumen = npc != null ? npc.transform : null;
        if (!Limites("Chao_Vila", out Bounds vila))
        {
            return false;
        }

        alvoVila = lumen != null ? lumen.position : vila.center;
        Vector3 longe = Direcao(alvoVila, vila.center, Vector3.back);
        Vector3 inicio = Dentro(alvoVila + longe * 12f, vila, 2f);
        Teleportar(NoChao(inicio, vila), alvoVila - inicio);
        follow.overShoulder = false;
        cine.Plano = () => Lateral(bip, 3.6f, 0.6f, 1.2f);
        return true;
    }

    private IEnumerator Vila()
    {
        for (float t = 0f; t < 6.5f; t += Q)
        {
            Vector3 d = alvoVila - bip.position;
            d.y = 0f;
            if (d.magnitude < 3f)
            {
                piloto.Soltar();
            }
            else
            {
                piloto.MoverNaDirecao(d.normalized, t > 0.8f);
            }

            if (Mathf.Abs(t - 3f) < Q * 0.5f)
            {
                piloto.Apertar(TrailerPilot.Botao.Pulo);
            }

            yield return null;
        }
    }

    // ---------------- 2. Diálogo com o Lumen (cinemática do próprio jogo) ----------------

    private bool PrepararLumen()
    {
        if (lumen == null || DialogueUI.Instance == null)
        {
            return false;
        }

        Vector3 c = Centro(lumen);
        Vector3 lado = Direcao(c, Limites("Chao_Vila", out Bounds vila) ? vila.center : c - lumen.forward, lumen.forward);
        Vector3 p = c + lado * 1.6f;
        Teleportar(NoChao(p, vila), c - p);
        return true;
    }

    private IEnumerator Lumen()
    {
        piloto.Apertar(TrailerPilot.Botao.Interagir);
        float t = 0f;
        for (; t < 2f && !DialogueUI.Instance.Busy; t += Q)
        {
            if (t > 0.5f) piloto.Apertar(TrailerPilot.Botao.Interagir);
            yield return null;
        }

        if (!DialogueUI.Instance.Busy)
        {
            Debug.LogWarning("[Trailer] O diálogo do Lumen não abriu.");
            yield break;
        }

        // Avança uma fala a cada 3 s, até fechar.
        float proxima = 3f;
        for (t = 0f; DialogueUI.Instance.Busy && t < 26f; t += Q)
        {
            proxima -= Q;
            if (proxima <= 0f)
            {
                piloto.Apertar(TrailerPilot.Botao.Interagir);
                proxima = 3f;
            }

            yield return null;
        }

        yield return Esperar(1f);
    }

    // ---------------- 3. Pulso de Luz no cristal de treino ----------------

    private Transform cristal;

    private bool PrepararCristal()
    {
        PulseTrainingTarget alvo = FindAnyObjectByType<PulseTrainingTarget>();
        if (alvo == null || !Limites("Chao_Vila", out Bounds vila))
        {
            return false;
        }

        cristal = alvo.crystal != null ? alvo.crystal : alvo.transform;
        Vector3 c = Centro(cristal);
        Vector3 p = PontoLivre(c, 6f, 9f, vila, Direcao(c, vila.center, Vector3.back), alvo.transform);
        Teleportar(p, c - p);
        Mirar(c);
        return true;
    }

    private IEnumerator Cristal()
    {
        float proximo = 0.8f;
        for (float t = 0f; t < 7.5f; t += Q)
        {
            Mirar(Centro(cristal));
            piloto.Analogico = new Vector2(Mathf.Sin(t * 1.3f) * 0.5f, 0f);
            proximo -= Q;
            if (proximo <= 0f && t < 5f)
            {
                piloto.Apertar(TrailerPilot.Botao.Pulso);
                proximo = 0.9f;
            }

            yield return null;
        }
    }

    // ---------------- 4. Golpes no boneco de treino (câmera girando) ----------------

    private Transform boneco;

    private bool PrepararBoneco()
    {
        DummyRespawner r = FindAnyObjectByType<DummyRespawner>();
        if (r == null || r.dummy == null)
        {
            return false;
        }

        boneco = r.dummy.transform;
        Limites("Chao_Vila", out Bounds vila);
        Vector3 c = boneco.position;
        Vector3 p = c + Direcao(c, vila.center, Vector3.back) * 4.5f;
        Teleportar(NoChao(p, vila), c - p);
        follow.overShoulder = false;
        float angulo0 = Mathf.Atan2(p.x - c.x, p.z - c.z) * Mathf.Rad2Deg + 70f;
        float inicio = Time.time;
        cine.Plano = () =>
        {
            Vector3 meio = Vector3.Lerp(bip.position, boneco.position, 0.4f) + Vector3.up * alturaBip * 0.55f;
            float a = (angulo0 + (Time.time - inicio) * 14f) * Mathf.Deg2Rad;
            return new TrailerCamera.Enquadramento(meio + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3f + Vector3.up * 0.45f, meio);
        };
        return true;
    }

    private IEnumerator Boneco()
    {
        float golpe = 0f;
        int golpes = 0;
        for (float t = 0f; t < 8f; t += Q)
        {
            Vector3 d = boneco.position - bip.position;
            d.y = 0f;
            if (d.magnitude > 1.7f && golpes < 4)
            {
                piloto.MoverNaDirecao(d.normalized);
            }
            else
            {
                piloto.Soltar();
                if (golpes == 0) bip.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                golpe -= Q;
                if (golpe <= 0f && golpes < 4)
                {
                    piloto.Apertar(TrailerPilot.Botao.Golpe);
                    golpes++;
                    golpe = 1.15f;
                }
                else if (golpes >= 4 && golpe <= 0f)
                {
                    // Dash para trás no fim do combo.
                    piloto.MoverNaDirecao(-d.normalized);
                    piloto.Apertar(TrailerPilot.Botao.Dash);
                    golpe = 99f;
                }
            }

            yield return null;
        }
    }

    // ---------------- 5. Pátio: corrida com dash (câmera na frente) ----------------

    private Vector3 destinoPatio;

    private bool PrepararPatioCorrida()
    {
        if (!Limites("Chao_Patio", out Bounds patio))
        {
            return false;
        }

        Vector3 entrada = Limites("Chao_Vila", out Bounds vila) ? vila.center : patio.center - Vector3.forward * 10f;
        Vector3 deFora = Direcao(patio.center, entrada, Vector3.back);
        destinoPatio = NoChao(patio.center, patio);
        Vector3 inicio = PontoLivre(destinoPatio, 11f, 15f, patio, deFora, null);
        Teleportar(inicio, destinoPatio - inicio);
        Mirar(destinoPatio + Vector3.up * alturaBip * 0.6f);
        return true;
    }

    private IEnumerator PatioCorrida()
    {
        for (float t = 0f; t < 6f; t += Q)
        {
            Vector3 d = destinoPatio - bip.position;
            d.y = 0f;
            Mirar(destinoPatio + Vector3.up * alturaBip * 0.6f);
            piloto.Analogico = d.magnitude > 1.5f ? new Vector2(Mathf.Sin(t * 1.7f) * 0.25f, 1f) : Vector2.zero;
            piloto.Correr = true;
            if (Mathf.Abs(t - 2.2f) < Q * 0.5f || Mathf.Abs(t - 4.2f) < Q * 0.5f)
            {
                piloto.Apertar(TrailerPilot.Botao.Dash);
            }

            yield return null;
        }
    }

    // ---------------- 6. Pátio: combate com Sentinelas (câmera do jogo) ----------------

    private bool PrepararPatioLuta()
    {
        Transform g = SentinelaViva(Limites("Chao_Patio", out Bounds patio) ? patio.center : bip.position);
        if (g == null)
        {
            return false;
        }

        Vector3 p = PontoLivre(Centro(g), 7f, 10f, patio, Direcao(g.position, patio.center, Vector3.back), g);
        Teleportar(p, g.position - p);
        Mirar(Centro(g));
        return true;
    }

    private IEnumerator PatioLuta()
    {
        yield return Combater(() => SentinelaViva(bip.position), 12f, 6f, false);
    }

    // ---------------- 7. Labirinto: a chave ----------------

    private Transform chave;

    private bool PrepararLabirinto()
    {
        MazeKey k = FindAnyObjectByType<MazeKey>();
        if (k == null || !Limites("Chao_Labirinto", out Bounds lab))
        {
            return false;
        }

        chave = k.transform;
        // Na mesma célula (4 m), um pouco ao lado: sem parede no meio.
        Vector3 p = chave.position + new Vector3(1.5f, 0f, -1.2f);
        p = NoChao(p, lab);
        Teleportar(p, chave.position - p);
        // Câmera baixa atrás da chave: o Bip vem na direção dela e a pega.
        Vector3 paraBip = Direcao(chave.position, p, Vector3.back);
        Vector3 cameraFixa = chave.position - paraBip * 1.4f + Vector3.up * 0.9f;
        follow.overShoulder = false;
        cine.Plano = () => new TrailerCamera.Enquadramento(cameraFixa,
            Vector3.Lerp(bip.position + Vector3.up * alturaBip * 0.5f, chave.position + Vector3.up * 0.4f, 0.35f));
        return true;
    }

    private IEnumerator Labirinto()
    {
        yield return Esperar(0.6f);
        for (float t = 0f; t < 3.5f; t += Q)
        {
            if (chave != null && chave.gameObject.activeInHierarchy)
            {
                Vector3 d = chave.position - bip.position;
                d.y = 0f;
                piloto.MoverNaDirecao(d.magnitude > 0.3f ? d.normalized * 0.6f : Vector3.zero);
            }
            else
            {
                piloto.Soltar();
            }

            yield return null;
        }
    }

    // ---------------- 8. Forja: entrada e cinemática do chefe ----------------

    private BossController chefe;

    private bool PrepararForja()
    {
        chefe = FindAnyObjectByType<BossController>();
        if (chefe == null || !Limites(chefe.arenaName, out Bounds arena))
        {
            chefe = null;
            return false;
        }

        Vector3 de = Limites("Chao_Patio", out Bounds patio) ? patio.center : arena.center - chefe.transform.forward * 20f;
        Vector3 dir = Direcao(arena.center, de, -chefe.transform.forward);
        float raio = Mathf.Min(arena.extents.x, arena.extents.z);
        Vector3 p = arena.center + dir * raio * 0.95f;
        // Fica fora da arena, entrando: o chefe acorda quando o Bip pisa nela.
        for (int i = 0; i < 20 && chefe.IsInsideArena(p); i++)
        {
            p += dir * 0.5f;
        }

        Teleportar(NoChao(p, arena), arena.center - p);
        return true;
    }

    private IEnumerator ForjaIntro()
    {
        // Anda até a arena (a cinemática começa ao entrar).
        float t = 0f;
        for (; t < 6f && !BossIntroCinematic.Playing; t += Q)
        {
            Mirar(Centro(chefe.transform));
            piloto.Analogico = new Vector2(0f, 0.7f);
            yield return null;
        }

        piloto.Soltar();
        for (t = 0f; t < 22f && BossIntroCinematic.Playing; t += Q)
        {
            yield return null;
        }

        yield return Esperar(1f);
    }

    // ---------------- 9 e 10. Luta com o Imperador Rubro ----------------

    private IEnumerator ChefeLuta()
    {
        bool fase2 = false;
        float t = 0f;
        IEnumerator luta = Combater(() => chefe != null ? chefe.transform : null, 22f, 9f, true);
        while (luta.MoveNext())
        {
            t += Q;
            if (!fase2 && t > 9f && chefe.health != null && !chefe.health.invulnerable)
            {
                // Leva o chefe à Fase 2 (rugido, aura, espinhos, invocação).
                float alvo = chefe.health.maxHealth * 0.45f;
                int dano = Mathf.CeilToInt((chefe.health.Current - alvo) / Mathf.Max(0.1f, chefe.health.damageMultiplier));
                if (dano > 0) chefe.health.TakeDamage(dano);
                fase2 = true;
            }

            yield return luta.Current;
        }
    }

    private IEnumerator ChefeDerrota()
    {
        bool morto = false;
        float t = 0f;
        IEnumerator luta = Combater(() => chefe != null && chefe.health.Current > 0 ? chefe.transform : null, 6f, 8f, true);
        while (luta.MoveNext())
        {
            t += Q;
            yield return luta.Current;
        }

        for (t = 0f; t < 4f && !morto; t += Q)
        {
            Mirar(Centro(chefe.transform));
            if (chefe.health != null && !chefe.health.invulnerable && chefe.health.Current > 0)
            {
                chefe.health.damageMultiplier = 1f;
                chefe.health.TakeDamage(chefe.health.Current);
            }

            morto = chefe.health == null || chefe.health.Current <= 0;
            yield return null;
        }

        piloto.Soltar();
        // Câmera de cinema girando em volta do chefe caído, com o Bip no quadro.
        follow.overShoulder = false;
        float altura = Mathf.Max(2f, Limites(chefe.transform).size.y);
        Vector3 doBip = Direcao(chefe.transform.position, bip.position, -chefe.transform.forward);
        float angulo0 = Mathf.Atan2(doBip.x, doBip.z) * Mathf.Rad2Deg + 35f;
        float inicio = Time.time;
        cine.suavizar = 2.5f;
        cine.Plano = () =>
        {
            Vector3 foco = Vector3.Lerp(chefe.transform.position, bip.position, 0.3f) + Vector3.up * altura * 0.35f;
            float a = (angulo0 + (Time.time - inicio) * 9f) * Mathf.Deg2Rad;
            return new TrailerCamera.Enquadramento(foco + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * altura * 1.9f + Vector3.up * altura * 0.25f, foco);
        };
        yield return Esperar(8f); // queda do chefe
        cine.suavizar = 5f;
    }

    // Combate genérico: mira no alvo, anda de lado, dispara o Pulso, dá dash
    // quando o alvo chega perto (ou o chefe investe) e golpeia de perto.
    private IEnumerator Combater(System.Func<Transform> alvoAtual, float duracao, float distancia, bool contraChefe)
    {
        float lado = 1f, trocarLado = 1.8f, pulso = 0.4f, dash = 1.5f, golpe = 0f;
        for (float t = 0f; t < duracao; t += Q)
        {
            trocarLado -= Q;
            pulso -= Q;
            dash -= Q;
            golpe -= Q;
            Transform alvo = alvoAtual();
            if (alvo == null)
            {
                piloto.Soltar();
                yield return null;
                continue;
            }

            Mirar(Centro(alvo));
            Vector3 d = alvo.position - bip.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (trocarLado <= 0f)
            {
                lado = -lado;
                trocarLado = Random.Range(1.5f, 2.6f);
            }

            Vector2 stick = new Vector2(lado * 0.85f, 0f);
            if (dist > distancia + 3f) stick.y = 0.9f;
            else if (dist < distancia - 2f) stick.y = -0.8f;

            bool atordoado = contraChefe && chefe.StateName == nameof(StunState);
            float pertoDoCorpo = contraChefe ? chefe.BodyRadius() + 1.6f : 2.4f;
            if (atordoado)
            {
                stick = dist > pertoDoCorpo ? new Vector2(0f, 1f) : Vector2.zero;
            }

            piloto.Analogico = Vector2.ClampMagnitude(stick, 1f);
            piloto.Correr = dist > distancia + 6f || atordoado;

            if (pulso <= 0f && dist < 28f && dist > pertoDoCorpo)
            {
                piloto.Apertar(TrailerPilot.Botao.Pulso);
                pulso = Random.Range(0.55f, 0.95f);
            }

            bool perigo = contraChefe
                ? (chefe.StateName == nameof(ChargeState) && dist < 14f) || (!atordoado && dist < pertoDoCorpo + 1.5f)
                : dist < 2f && Random.value < 0.02f;
            if (perigo && dash <= 0f)
            {
                piloto.Apertar(TrailerPilot.Botao.Dash);
                dash = 1.3f;
            }

            if (dist <= pertoDoCorpo && golpe <= 0f && (!contraChefe || atordoado))
            {
                piloto.Apertar(TrailerPilot.Botao.Golpe);
                golpe = 1.1f;
            }

            yield return null;
        }
    }

    // ---------------- ajudantes ----------------

    private string Pasta()
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", pastaDeSaida));
    }

    private static IEnumerator Esperar(float segundos)
    {
        for (float t = 0f; t < segundos; t += Q)
        {
            yield return null;
        }
    }

    private void Teleportar(Vector3 posicao, Vector3 olhar)
    {
        CharacterController cc = bip.GetComponent<CharacterController>();
        bool ligado = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;
        bip.position = posicao;
        olhar.y = 0f;
        if (olhar.sqrMagnitude > 0.01f)
        {
            bip.rotation = Quaternion.LookRotation(olhar.normalized, Vector3.up);
        }

        if (cc != null) cc.enabled = ligado;
        Physics.SyncTransforms();
        if (follow != null) follow.ApontarPara(olhar, 8f);
        if (cine != null) cine.Cortar();
    }

    // Câmera de ombro mirando num ponto do mundo (o Pulso vai para o centro da tela).
    private void Mirar(Vector3 ponto)
    {
        if (follow == null || cam == null)
        {
            return;
        }

        Vector3 d = ponto - cam.transform.position;
        float h = new Vector2(d.x, d.z).magnitude;
        follow.ApontarPara(d, -Mathf.Atan2(d.y, h) * Mathf.Rad2Deg);
    }

    private TrailerCamera.Enquadramento Lateral(Transform alvo, float lado, float altura, float frente)
    {
        Vector3 f = alvo.forward;
        f.y = 0f;
        f = f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        Vector3 foco = alvo.position + Vector3.up * alturaBip * 0.6f;
        Vector3 p = foco + Vector3.Cross(Vector3.up, f) * lado + Vector3.up * altura + f * frente;
        return new TrailerCamera.Enquadramento(p, foco + f * 0.8f);
    }

    private Transform SentinelaViva(Vector3 perto)
    {
        Transform melhor = null;
        float menor = float.MaxValue;
        foreach (GuardAI g in FindObjectsByType<GuardAI>())
        {
            Health h = g.GetComponent<Health>();
            if (!g.isActiveAndEnabled || (h != null && h.Current <= 0))
            {
                continue;
            }

            float d = (g.transform.position - perto).sqrMagnitude;
            if (d < menor)
            {
                menor = d;
                melhor = g.transform;
            }
        }

        return melhor;
    }

    private Vector3 Centro(Transform t)
    {
        if (t == null)
        {
            return bip.position;
        }

        if (!renderers.TryGetValue(t, out Renderer[] rs) || rs == null)
        {
            rs = t.GetComponentsInChildren<Renderer>();
            renderers[t] = rs;
        }

        bool achou = false;
        Bounds b = default;
        foreach (Renderer r in rs)
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
            {
                continue;
            }

            if (!achou) { b = r.bounds; achou = true; }
            else b.Encapsulate(r.bounds);
        }

        return achou ? b.center : t.position + Vector3.up * 1f;
    }

    private static Bounds Limites(Transform t)
    {
        Bounds b = new Bounds(t.position, Vector3.one);
        bool achou = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (!achou) { b = r.bounds; achou = true; }
            else b.Encapsulate(r.bounds);
        }

        return b;
    }

    private static bool Limites(string nome, out Bounds b)
    {
        b = default;
        GameObject go = GameObject.Find(nome);
        if (go == null)
        {
            return false;
        }

        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            b = r.bounds;
            return true;
        }

        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            b = c.bounds;
            return true;
        }

        b = Limites(go.transform);
        return true;
    }

    // Direção horizontal de "de" para "para" (ou o padrão, se coincidirem).
    private static Vector3 Direcao(Vector3 de, Vector3 para, Vector3 padrao)
    {
        Vector3 d = para - de;
        d.y = 0f;
        if (d.sqrMagnitude < 0.25f)
        {
            d = padrao;
            d.y = 0f;
        }

        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
    }

    private static Vector3 Dentro(Vector3 p, Bounds area, float margem)
    {
        p.x = Mathf.Clamp(p.x, area.min.x + margem, area.max.x - margem);
        p.z = Mathf.Clamp(p.z, area.min.z + margem, area.max.z - margem);
        return p;
    }

    // Ponto em volta do alvo, entre minimo e maximo metros, dentro da área, com
    // visão livre até o alvo e espaço atrás para a câmera de ombro. Prefere a
    // direção "preferida"; sem nenhum livre, usa o ponto nessa direção.
    private Vector3 PontoLivre(Vector3 alvo, float minimo, float maximo, Bounds area, Vector3 preferida, Transform ignorar)
    {
        int mascara = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Enemy", "Ignore Raycast");
        Vector3 melhor = NoChao(Dentro(alvo + preferida * maximo, area, 1.5f), area);
        float melhorNota = float.MinValue;
        for (int anel = 0; anel < 3; anel++)
        {
            float raio = Mathf.Lerp(maximo, minimo, anel / 2f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 p = alvo + dir * raio;
                if (p.x < area.min.x + 1.5f || p.x > area.max.x - 1.5f || p.z < area.min.z + 1.5f || p.z > area.max.z - 1.5f)
                {
                    continue;
                }

                p = NoChao(p, area);
                Vector3 olho = p + Vector3.up * alturaBip * 0.8f;
                if (Bloqueado(olho, alvo, mascara, ignorar) ||
                    Bloqueado(olho, olho + dir * 3f + Vector3.up * 0.8f, mascara, null) ||
                    Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * alturaBip, 0.35f, mascara, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                float nota = Vector3.Dot(dir, preferida) - anel * 0.15f;
                if (nota > melhorNota)
                {
                    melhorNota = nota;
                    melhor = p;
                }
            }
        }

        if (melhorNota == float.MinValue)
        {
            Debug.LogWarning("[Trailer] Nenhum ponto livre em volta do alvo; usando o padrão.");
        }

        return melhor;
    }

    private static bool Bloqueado(Vector3 de, Vector3 para, int mascara, Transform ignorar)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(de, para - de, Vector3.Distance(de, para), mascara, QueryTriggerInteraction.Ignore))
        {
            if (ignorar == null || !hit.transform.IsChildOf(ignorar))
            {
                return true;
            }
        }

        return false;
    }

    // Ponto no chão da área (raio de cima do piso para baixo, ignora o teto).
    private static Vector3 NoChao(Vector3 p, Bounds piso)
    {
        Vector3 origem = new Vector3(p.x, piso.max.y + 1.2f, p.z);
        int mascara = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Enemy", "Ignore Raycast");
        if (Physics.Raycast(origem, Vector3.down, out RaycastHit hit, 4f, mascara, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * 0.05f;
        }

        return new Vector3(p.x, piso.max.y + 0.05f, p.z);
    }
}
