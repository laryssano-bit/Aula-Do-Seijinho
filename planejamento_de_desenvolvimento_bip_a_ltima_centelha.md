# Planejamento de Desenvolvimento: BIP — A Última Centelha

* **Gênero:** RPG de Ação 3D (Terceira Pessoa)
* **Engine:** Unity 6 LTS (Template 3D URP)
* **Escopo:** 20 Horas de Desenvolvimento (Estruturado em 5 Marcos / Sprints de 4 horas)
* **Plataforma Alvo:** PC (Windows/Linux)

---

## 1. Visão Geral e Narrativa (GDD Resumido)

### Premissa
**"A coragem não depende de tamanho."** Em *Engrenópolis*, o **Núcleo Aurora** mantém a luz e a paz entre todos os autômatos. Quando o ex-capitão da guarda, agora conhecido como **Imperador Rubro**, rouba e corrompe o Núcleo na Forja Carmesim, toda a cidade cai sob seu controle — exceto **Bip**, um pequeno robô de manutenção obsoleto, desconectado da rede central.

### Estrutura em 3 Atos
1. **Ato I — A Queda:** O roubo do Núcleo Aurora e a corrupção das Sentinelas (olhos vermelhos).
2. **Ato II — O Chamado:** Bip encontra o mago **Arcano Lumen**, descobre seu destino e aprende a habilidade **Pulso de Luz**.
3. **Ato III — A Centelha:** Bip atravessa o Pátio das Sentinelas, invade a Forja Carmesim, derrota o Imperador e restaura a luz azul de Engrenópolis.

---

## 2. Level Design e Progressão Espacial

O mapa é construído em **progressão linear contínua** (sem telas de carregamento entre zonas), dividido em três áreas distintas com identidade visual e sonora próprias:

| Zona | Função | Atmosfera e Iluminação | Mecânicas Principais | Entidades |
| :--- | :--- | :--- | :--- | :--- |
| **1. Vila Engrenagem** | Tutorial & Hub Seguro | Oficinas, engrenagens gigantes, luz azul suave, música calma. | Movimentação, pulo, diálogo, treino de combate. | **Bip** (Player), **Arcano Lumen** (NPC), Boneco de Treino. |
| **2. Pátio das Sentinelas** | Desafio & Furtividade/Combate | Muralhas metálicas, holofotes vermelhos, caixas de cobertura. | Combate corpo a corpo, uso de cobertura, furtividade/desvio. | **4 a 6 Sentinelas Rubras** (IA com NavMesh). |
| **3. Forja Carmesim** | Clímax & Boss Fight | Arena circular sobre fendas de lava, faíscas, tambores pesados. | Esquiva, janela de atordoamento, gestão de arena. | **Imperador Rubro** (Boss), 4 Pilares destrutíveis. |

---

## 3. Sistemas e Arquitetura Técnica

### 3.1. Entidades Principais
* **Bip (Herói):** Controlado via `CharacterController` e *New Input System*. Possui ataque corpo a corpo (hitbox ativada por *Animation Event*) e ataque à distância (**Pulso de Luz**: projétil com `Rigidbody` e *cooldown* de 2s).
* **Sistema Universal de Vida (`Health.cs`):** Componente modular compartilhado por Bip, Sentinelas e Boss. Gerencia pontos de vida, `TakeDamage()`, invulnerabilidade temporária e o evento `OnDeath`.
* **Arcano Lumen (NPC):** Utiliza `SphereCollider` (*Trigger*) para interação contextual ("Pressione E") e `ScriptableObjects` (`DialogueData`) para exibir falas via *TextMeshPro* e desbloquear habilidades/missões.

### 3.2. Inteligência Artificial
* **Sentinelas Rubras (Máquina de Estados Simples + NavMesh):**
  * *Estados:* `Patrulha` (Waypoints em loop) $\rightarrow$ `Suspeita` $\rightarrow$ `Perseguir` $\rightarrow$ `Atacar` (distância $\le 2\text{m}$, *cooldown* $1.5\text{s}$) $\rightarrow$ `Retornar` (após 4s sem linha de visão).
  * *Sensores:* Cone de visão (distância + ângulo) validado por `Physics.Raycast` para evitar visão através de obstáculos (`NavMeshObstacle` com *Carve*).
* **Imperador Rubro (State Machine Hierárquica / 2 Fases):**
  * *Arquitetura:* Interface `IState` (`Enter()`, `Tick()`, `Exit()`) gerenciada por `BossStateMachine`.
  * *Regras de Ouro:* Todo ataque possui **telegrafia (aviso visual/sonoro) de no mínimo 1 segundo**; usar o *Pulso de Luz* logo após a Investida aplica o estado **Atordoado (3s, dano recebido x2)**.

---

## 4. Cronograma de Produção (Roadmap de 20 Horas)

O desenvolvimento está dividido em **5 Marcos (Sprints)** de 4 horas cada, focando em entregas funcionais incrementais.

### Marco 1: Fundamentos, Greybox e Movimentação (Horas 01 – 04)
* **Objetivo:** Ter o fluxo espacial completo jogável e o controle do personagem responsivo.
* **Tarefas:**
  * [ ] Configurar projeto Unity 6 LTS (URP), estrutura de pastas (`Art`, `Prefabs`, `Scenes`, `Scripts`) e repositório Git com `.gitignore`.
  * [ ] Bloquear as 3 zonas em linha reta usando **ProBuilder** (*Vila $\rightarrow$ Pátio $\rightarrow$ Forja*) na cena `Scenes/Main`.
  * [ ] Configurar iluminação base (azul na Vila, vermelha na Forja).
  * [ ] Implementar movimentação 3D relativa à câmera (`CharacterController` + *Input System* + *Cinemachine*).
  * [ ] Configurar *Animator* com *Blend Tree* (`Idle`, `Andar`, `Correr`) dirigido pelo parâmetro `Speed`.
* **Critério de Aceite:** Bip atravessa todo o mapa bloqueado sem quedas ou colisões quebradas.

### Marco 2: Sistemas de Combate, Vida e Diálogo (Horas 05 – 08)
* **Objetivo:** Implementar o loop de interação narrativa e o conjunto de habilidades do jogador.
* **Tarefas:**
  * [ ] Criar o script universal `Health.cs`, configurar Tags (`Player`, `Enemy`) e Layers de colisão.
  * [ ] Implementar UI de barra de vida (*Slider*) para o Bip.
  * [ ] Posicionar Arcano Lumen na Vila com gatilho de interação (`Interactable.cs`) e UI de diálogo (`TextMeshPro` + `DialogueData`).
  * [ ] Programar desbloqueio do *Pulso de Luz* e atualização de objetivo de missão ao fim do diálogo.
  * [ ] Implementar ataque básico (hitbox sincronizada via *Animation Event*) e *Pulso de Luz* (projétil com partícula de impacto e recarga de 2s).
* **Critério de Aceite:** Jogador conversa com Lumen, recebe a habilidade e derrota um Boneco de Treino.

### Marco 3: Inteligência Artificial e Level Design de Desafio (Horas 09 – 12)
* **Objetivo:** Povoar o Pátio das Sentinelas com inimigos funcionais e táticos.
* **Tarefas:**
  * [ ] Instalar pacote *AI Navigation*, configurar `NavMeshSurface` no Pátio e aplicar `NavMeshObstacle` (*Carve*) nas caixas.
  * [ ] Implementar máquina de estados das Sentinelas (`Patrulha`, `Suspeita`, `Perseguir`, `Atacar`, `Retornar`).
  * [ ] Desenvolver sistema de detecção por cone de visão + `Raycast` com visualização via `OnDrawGizmos`.
  * [ ] Sincronizar velocidade do `NavMeshAgent` com as animações de locomoção e ataque.
  * [ ] Transformar a Sentinela em *Prefab* e distribuir 4 a 6 unidades pelo Pátio, ajustando velocidades e raios de visão.
* **Critério de Aceite:** Sentinelas patrulham rotas, detectam Bip ao entrar no campo de visão, perseguem desviando de caixas e retornam caso o percam de vista.

### Marco 4: Arquitetura do Boss — Imperador Rubro (Horas 13 – 16)
* **Objetivo:** Desenvolver e testar isoladamente toda a IA e fases do chefe final.
* **Tarefas:**
  * [ ] Criar cena de teste isolada para o Boss.
  * [ ] Estruturar arquitetura de estados (`IState` e `BossStateMachine`).
  * [ ] **Fase 1 (100% a 51% HP):** Implementar perseguição (`NavMeshAgent`), *Golpe de Escudo* ($\le 4\text{m}$) e *Investida* ($> 10\text{m}$ com aviso de 1s).
  * [ ] **Mecânica de Fraqueza:** Implementar estado `Atordoado` (3s, multiplicador de dano x2) ao ser atingido pelo *Pulso de Luz* pós-investida.
  * [ ] **Transição e Fase 2 ($\le 50\%$ HP):** Estado `Rugido` (2s invulnerável), *Chuva de Espinhos* (telegrafia no chão + dano após 1s), invocação de 2 Sentinelas e *Investida Dupla*.
  * [ ] Implementar estado de `Morte` e atalhos de teclado (Debug) para forçar estados durante testes.
* **Critério de Aceite:** Luta completa funcional na cena de teste com transição fluida entre fases e resposta correta ao *Pulso de Luz*.

### Marco 5: Batalha Final, Game Feel e Build (Horas 17 – 20)
* **Objetivo:** Integrar o Boss na cena principal, aplicar polimento audiovisual (*Juice*) e gerar o executável.
* **Tarefas:**
  * [ ] Construir a arena da Forja Carmesim com 4 pilares de cobertura destrutíveis, portão de trancamento por gatilho e *Checkpoint* na entrada (Lumen cura Bip).
  * [ ] Criar *Cutscene* de introdução do Boss ("Despertar") usando *Timeline* e *Cinemachine*, seguida da barra de vida do Boss na UI e música de combate.
  * [ ] Implementar mudança ambiental na Fase 2 (luzes da arena ficam vermelhas, pilares racham).
  * [ ] Adicionar *Game Feel*: partículas de faísca, aura vermelha na Fase 2, *Hit-stop* ($0.05\text{s}$), *Camera Shake* e efeitos sonoros (SFX).
  * [ ] Configurar condições de Vitória (restauração do Núcleo e retorno da luz azul) e Derrota (*respawn* rápido $< 30\text{s}$ no checkpoint).
  * [ ] Realizar bateria de *Playtest* (foco na duração alvo de 3 a 5 minutos da luta final) e gerar a *Build* final.
* **Critério de Aceite:** Jogo completo jogável do início aos créditos/vitória sem erros críticos.

---

## 5. Checklist de Polimento e Balanceamento (QA)

* [ ] **Regra de Telegrafia:** Todos os ataques do Boss e das Sentinelas possuem aviso visual/sonoro claro de pelo menos **1.0 segundo** antes do impacto?
* [ ] **Ciclo de Derrota Rápido:** Ao morrer na Forja Carmesim, o jogador retorna à ação em **menos de 30 segundos**?
* [ ] **Clareza de Objetivo:** O jogador entende visualmente que deve usar o *Pulso de Luz* após a investida do Boss?
* [ ] **Pacing da Batalha Final:** A luta contra o Imperador Rubro dura entre **3 e 5 minutos** em ritmo normal?