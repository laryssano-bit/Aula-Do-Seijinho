using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

// Menu: Bip_project/Cenário/Espalhar Robôs Desativados (Pátio e Vila)
// Espalha robôs caídos (Robo_Rig.glb: o Robo.glb com esqueleto de 13 ossos e
// malha reduzida) pelos cantos do Pátio das Sentinelas e por alguns pontos da
// Vila, sentados contra a parede ou deitados no chão. As poses são feitas
// girando os ossos, sem animação. Ficam com a altura do Bip, longe de portões,
// NPCs, Sentinelas e rotas de patrulha; têm collider e as Sentinelas desviam
// deles (NavMeshObstacle), sem refazer o NavMesh.
// Rodar de novo recria tudo. Ctrl+Z desfaz.
public static class RobosSetup
{
    private const string MenuPath = "Bip_project/Cenário/Espalhar Robôs Desativados (Pátio e Vila)";
    private const string ModelPath = "Assets/_Project/Art/Characters/Robo/Robo_Rig.glb";
    internal const string RootName = "Robos_Desativados";

    private const float HeightInBips = 1f;      // altura em pé, em relação ao Bip
    private const float KeepClearRadius = 3f;   // distância de portões, NPCs, inimigos e rotas
    private const float ExitClearance = 2f;     // folga em volta da saída da Vila
    private const float WallGap = 0.03f;        // folga entre a mochila e a parede
    private const float FloorSink = 0.02f;      // afunda um pouco, para não parecer flutuar
    private const float LyingInset = 2.6f;      // distância da parede dos robôs deitados
    private const float WallSearchInset = 4f;   // de quão dentro procura a parede
    private const float SlideStep = 1.2f;       // se o lugar estiver ocupado, anda isto pela parede
    private const int SlideTries = 16;

    private class Pose
    {
        public string Nome;
        public bool Sentado;
        public Vector3 Corpo;                    // giro do robô inteiro
        public (string osso, Vector3 giro)[] Ossos;
    }

    private static readonly Pose[] Poses =
    {
        new Pose
        {
            Nome = "sentado_encostado", Sentado = true, Corpo = new Vector3(-14f, 0f, 0f),
            Ossos = new[]
            {
                ("Chest", new Vector3(2f, 0f, 0f)),
                ("Head", new Vector3(26f, 0f, 10f)),
                ("UpperLeg_L", new Vector3(-92f, -14f, 0f)),
                ("UpperLeg_R", new Vector3(-88f, 16f, 0f)),
                ("UpperArm_L", new Vector3(-14f, 0f, -4f)),
                ("UpperArm_R", new Vector3(-4f, 0f, 4f)),
                ("LowerArm_L", new Vector3(-12f, 0f, 0f)),
                ("LowerArm_R", new Vector3(-6f, 0f, 0f)),
            },
        },
        new Pose
        {
            Nome = "sentado_torto", Sentado = true, Corpo = new Vector3(-12f, 0f, 5f),
            Ossos = new[]
            {
                ("Chest", new Vector3(2f, 6f, 4f)),
                ("Head", new Vector3(18f, -18f, 14f)),
                ("UpperLeg_L", new Vector3(-97f, -22f, 0f)),
                ("UpperLeg_R", new Vector3(-94f, 8f, 0f)),
                ("LowerLeg_R", new Vector3(6f, 0f, 0f)),
                ("UpperArm_L", new Vector3(-30f, 0f, -6f)),
                ("UpperArm_R", new Vector3(2f, 0f, 6f)),
                ("LowerArm_L", new Vector3(-24f, 0f, 0f)),
            },
        },
        new Pose
        {
            Nome = "deitado_costas", Sentado = false, Corpo = new Vector3(-84f, 0f, 0f),
            Ossos = new[]
            {
                ("Head", new Vector3(2f, 24f, 0f)),
                ("UpperLeg_L", new Vector3(6f, -12f, -6f)),
                ("UpperLeg_R", new Vector3(-14f, 8f, 6f)),
                ("LowerLeg_R", new Vector3(16f, 0f, 0f)),
                ("UpperArm_L", new Vector3(24f, 0f, -24f)),
                ("UpperArm_R", new Vector3(10f, 0f, 14f)),
                ("LowerArm_L", new Vector3(6f, 0f, 0f)),
            },
        },
        new Pose
        {
            Nome = "deitado_lado", Sentado = false, Corpo = new Vector3(0f, 0f, 84f),
            Ossos = new[]
            {
                ("Chest", new Vector3(4f, 0f, 0f)),
                ("Head", new Vector3(12f, 0f, 4f)),
                ("UpperLeg_L", new Vector3(-30f, 0f, 14f)),
                ("UpperLeg_R", new Vector3(-12f, 0f, 0f)),
                ("LowerLeg_L", new Vector3(24f, 0f, 0f)),
                ("UpperArm_L", new Vector3(-58f, 0f, 16f)),
                ("UpperArm_R", new Vector3(-20f, 0f, 0f)),
                ("LowerArm_L", new Vector3(-30f, 0f, 0f)),
            },
        },
        new Pose
        {
            Nome = "deitado_brucos", Sentado = false, Corpo = new Vector3(88f, 0f, 0f),
            Ossos = new[]
            {
                ("Head", new Vector3(-4f, 34f, 0f)),
                ("UpperLeg_L", new Vector3(6f, -8f, 0f)),
                ("UpperLeg_R", new Vector3(-4f, 10f, 0f)),
                ("UpperArm_L", new Vector3(14f, 0f, -22f)),
                ("UpperArm_R", new Vector3(30f, 0f, 16f)),
                ("LowerArm_L", new Vector3(10f, 0f, 0f)),
                ("LowerArm_R", new Vector3(8f, 0f, 0f)),
            },
        },
    };

    // Um lugar na borda: lado (para onde fica a parede) e posição ao longo dela (0 a 1).
    private struct Lugar
    {
        public Vector3 Parede;
        public float Ao;
        public int Pose;

        public Lugar(Vector3 parede, float ao, int pose)
        {
            Parede = parede;
            Ao = ao;
            Pose = pose;
        }
    }

    private static readonly Lugar[] NoPatio =
    {
        // Um sentado e um deitado em cada canto...
        new Lugar(Vector3.left, 0.07f, 0), new Lugar(Vector3.back, 0.12f, 2),
        new Lugar(Vector3.right, 0.07f, 1), new Lugar(Vector3.back, 0.88f, 3),
        new Lugar(Vector3.left, 0.93f, 1), new Lugar(Vector3.forward, 0.12f, 4),
        new Lugar(Vector3.right, 0.93f, 0), new Lugar(Vector3.forward, 0.88f, 2),
        // ...e um no meio de cada lateral.
        new Lugar(Vector3.left, 0.5f, 3), new Lugar(Vector3.right, 0.5f, 0),
    };

    private static readonly Lugar[] NaVila =
    {
        new Lugar(Vector3.left, 0.3f, 1), new Lugar(Vector3.right, 0.7f, 0),
        new Lugar(Vector3.back, 0.7f, 2), new Lugar(Vector3.forward, 0.2f, 4),
        new Lugar(Vector3.right, 0.25f, 3), new Lugar(Vector3.left, 0.75f, 0),
        new Lugar(Vector3.back, 0.25f, 1), new Lugar(Vector3.forward, 0.8f, 0),
    };

    [MenuItem(MenuPath)]
    private static void EspalharPeloMenu()
    {
        EditorUtility.DisplayDialog("Robôs", Espalhar(), "OK");
    }

    // Devolve o relatório. Também usado por PatioTamanhoSetup.
    internal static string Espalhar()
    {
        GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject patio = LabirintoSetup.Encontrar("Chao_Patio");
        GameObject vila = LabirintoSetup.Encontrar("Chao_Vila");
        if (modelo == null || patio == null || vila == null ||
            !LabirintoSetup.Medir(patio, out Bounds bPatio) || !LabirintoSetup.Medir(vila, out Bounds bVila))
        {
            return modelo == null ? $"Não encontrei o modelo:\n{ModelPath}" : "Não encontrei o Pátio e a Vila. Abra a SampleScene.";
        }

        Undo.SetCurrentGroupName("Espalhar robôs");
        int grupo = Undo.GetCurrentGroup();
        GameObject antigo = LabirintoSetup.Encontrar(RootName);
        if (antigo != null)
        {
            Undo.DestroyObjectImmediate(antigo);
        }

        Physics.SyncTransforms();
        GameObject raiz = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(raiz, patio.scene);
        Undo.RegisterCreatedObjectUndo(raiz, "Criar robôs");

        float altura = 1.5f;
        Transform bip = BipLocator.FindRoot();
        if (bip != null && HitboxSetup.TentarMedirCorpo(bip.gameObject, out Bounds corpoDoBip))
        {
            altura = corpoDoBip.size.y;
        }

        altura *= HeightInBips;
        List<Vector3> evitar = PontosParaEvitar();
        int total = 0;
        int noPatio = EspalharEm(NoPatio, bPatio, "Patio", modelo, raiz.transform, altura, evitar, ref total);
        int naVila = EspalharEm(NaVila, bVila, "Vila", modelo, raiz.transform, altura, evitar, ref total);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(patio.scene);
        Selection.activeGameObject = raiz;

        string relatorio = $"Robôs: {noPatio} no Pátio e {naVila} na Vila ({altura:F2} m de altura em pé).";
        int faltou = NoPatio.Length + NaVila.Length - total;
        if (faltou > 0)
        {
            relatorio += $"\n{faltou} não couberam (lugar ocupado ou perto demais de portão, NPC ou patrulha).";
        }

        Debug.Log(relatorio + " Salve a cena (Ctrl+S).", raiz);
        return relatorio + "\nSalve a cena (Ctrl+S).";
    }

    [MenuItem(MenuPath, true)]
    private static bool Validar()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    // ---------- Onde pôr ----------

    private static int EspalharEm(Lugar[] lugares, Bounds area, string nomeDaArea, GameObject modelo, Transform pai,
        float altura, List<Vector3> evitar, ref int total)
    {
        int criados = 0;
        foreach (Lugar lugar in lugares)
        {
            Pose pose = Poses[lugar.Pose];
            GameObject robo = CriarRobo(modelo, pose, altura, out Bounds corpo);
            if (Encaixar(robo, corpo, pose, lugar, area, evitar, total))
            {
                total++;
                criados++;
                robo.name = $"Robo_{nomeDaArea}_{criados:00}_{pose.Nome}";
                robo.transform.SetParent(pai, true);
                Undo.RegisterCreatedObjectUndo(robo, "Criar robô");
                Physics.SyncTransforms();
            }
            else
            {
                Object.DestroyImmediate(robo);
            }
        }

        return criados;
    }

    // Tenta o lugar pedido e, se estiver ocupado, procura pela parede, para um lado e para o outro.
    private static bool Encaixar(GameObject robo, Bounds corpo, Pose pose, Lugar lugar, Bounds area,
        List<Vector3> evitar, int indice)
    {
        Vector3 fora = lugar.Parede;
        bool paredeEmX = Mathf.Abs(fora.x) > 0.5f;
        Vector3 aoLongo = paredeEmX ? Vector3.forward : Vector3.right;
        float comprimento = paredeEmX ? area.size.z : area.size.x;
        float ateBorda = paredeEmX ? area.extents.x : area.extents.z;
        float chao = area.max.y;
        Vector3 centro = new Vector3(area.center.x, chao, area.center.z);
        float rumoAoMeio = lugar.Ao < 0.5f ? 1f : -1f;

        for (int i = 0; i < SlideTries; i++)
        {
            // 0, +1, -1, +2, -2... passos, começando rumo ao meio da parede.
            float passos = (i + 1) / 2 * (i % 2 == 1 ? 1f : -1f);
            float desvio = (lugar.Ao - 0.5f) * comprimento + rumoAoMeio * SlideStep * passos;
            if (Mathf.Abs(desvio) > comprimento * 0.5f - 1.5f && i > 0)
            {
                continue; // passou do canto
            }

            Vector3 naBorda = centro + aoLongo * desvio;
            Quaternion giro;
            Vector3 posicao;
            if (pose.Sentado)
            {
                // De costas para a parede, com a mochila encostada nela.
                Vector3 origem = naBorda + fora * (ateBorda - WallSearchInset) + Vector3.up * 0.4f;
                if (!PatioIluminacaoSetup.AcharMuro(origem, fora, WallSearchInset + 2f, out RaycastHit muro))
                {
                    continue;
                }

                giro = Quaternion.LookRotation(-fora);
                posicao = muro.point - fora * (WallGap - corpo.min.z);
            }
            else
            {
                giro = Quaternion.Euler(0f, 37f + indice * 73f, 0f);
                posicao = naBorda + fora * (ateBorda - LyingInset);
            }

            posicao.y = AlturaDoChao(posicao, chao) - corpo.min.y - FloorSink;
            if (Livre(posicao, giro, corpo, evitar))
            {
                robo.transform.SetPositionAndRotation(posicao, giro);
                return true;
            }
        }

        return false;
    }

    private static bool Livre(Vector3 posicao, Quaternion giro, Bounds corpo, List<Vector3> evitar)
    {
        foreach (Vector3 e in evitar)
        {
            if (new Vector2(posicao.x - e.x, posicao.z - e.z).magnitude < KeepClearRadius)
            {
                return false;
            }
        }

        GameObject corredor = LabirintoSetup.Encontrar("Chao_Corredor");
        if (corredor != null && LabirintoSetup.Medir(corredor, out Bounds saida))
        {
            saida.Expand(new Vector3(ExitClearance * 2f, 100f, ExitClearance * 2f));
            if (saida.Contains(posicao))
            {
                return false;
            }
        }

        // Nada sólido no espaço do robô (paredes, casas, caixas, outros robôs); o chão não conta.
        Vector3 metade = corpo.extents - Vector3.one * 0.02f;
        foreach (Collider c in Physics.OverlapBox(posicao + giro * corpo.center, metade, giro, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.gameObject.layer != 2 && !EhChao(c))
            {
                return false;
            }
        }

        return true;
    }

    // Na Vila há dois pisos: o Chao_Vila e, um pouco acima, a Praca_Circular (100 x 100 m).
    private static bool EhChao(Collider c)
    {
        return c.name.StartsWith("Chao") || c.name == "Praca_Circular" || c.name == "Piso_Seguranca";
    }

    // Altura do piso mais alto naquele ponto (o que se vê e onde se pisa).
    private static float AlturaDoChao(Vector3 ponto, float reserva)
    {
        float altura = float.NegativeInfinity;
        Vector3 origem = new Vector3(ponto.x, reserva + 2f, ponto.z);
        foreach (RaycastHit hit in Physics.RaycastAll(origem, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (EhChao(hit.collider) && hit.collider.name != "Piso_Seguranca")
            {
                altura = Mathf.Max(altura, hit.point.y);
            }
        }

        return float.IsNegativeInfinity(altura) ? reserva : altura;
    }

    private static List<Vector3> PontosParaEvitar()
    {
        var pontos = new List<Vector3>();
        Juntar<PatioGate>(pontos);
        Juntar<PlayerMovement>(pontos);
        Juntar<Interactable>(pontos);
        Juntar<PulseTrainingTarget>(pontos);
        foreach (GuardAI guarda in Object.FindObjectsByType<GuardAI>(FindObjectsInactive.Exclude))
        {
            pontos.Add(guarda.transform.position);
            if (guarda.patrolRoute != null)
            {
                foreach (Transform ponto in guarda.patrolRoute)
                {
                    pontos.Add(ponto.position);
                }
            }
        }

        return pontos;
    }

    private static void Juntar<T>(List<Vector3> pontos) where T : Component
    {
        foreach (T c in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude))
        {
            pontos.Add(c.transform.position);
        }
    }

    // ---------- Robô ----------

    // Cria o robô na origem, já na pose. "corpo" é o espaço que ele ocupa, medido
    // na malha deformada, com o robô virado para +Z.
    private static GameObject CriarRobo(GameObject modelo, Pose pose, float altura, out Bounds corpo)
    {
        GameObject robo = new GameObject("Robo");
        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        visual.transform.SetParent(robo.transform, false);
        if (HitboxSetup.TentarMedirCorpo(robo, out Bounds emPe))
        {
            visual.transform.localScale *= altura / emPe.size.y;
        }

        var ossos = new Dictionary<string, Transform>();
        foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
        {
            ossos[t.name] = t;
        }

        foreach ((string osso, Vector3 giro) in pose.Ossos)
        {
            if (ossos.TryGetValue(osso, out Transform t))
            {
                t.localRotation = Quaternion.Euler(giro);
            }
            else
            {
                Debug.LogWarning($"Robô: o modelo não tem o osso '{osso}'.", modelo);
            }
        }

        visual.transform.localRotation = Quaternion.Euler(pose.Corpo) * visual.transform.localRotation;
        foreach (SkinnedMeshRenderer smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // Folga para o robô não sumir da tela com os membros fora da pose original.
            Bounds b = smr.localBounds;
            b.extents *= 1.4f;
            smr.localBounds = b;
        }

        if (!HitboxSetup.TentarMedirCorpo(robo, out corpo))
        {
            corpo = new Bounds(Vector3.up * altura * 0.25f, Vector3.one * altura * 0.5f);
        }

        BoxCollider caixa = robo.AddComponent<BoxCollider>();
        caixa.center = corpo.center;
        // Um pouco menor que o corpo, para o Bip não bater no ar em volta de mãos e antena.
        caixa.size = new Vector3(corpo.size.x * 0.8f, corpo.size.y * 0.85f, corpo.size.z * 0.85f);

        NavMeshObstacle obstaculo = robo.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = caixa.center;
        obstaculo.size = caixa.size;
        obstaculo.carving = true;

        // Se o NavMesh for refeito, o topo do robô não vira chão.
        robo.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        return robo;
    }
}
