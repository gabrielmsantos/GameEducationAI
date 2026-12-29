# GameEducationAI Framework — High-Level Architecture

## 1. Objetivo

O GameEducationAI é um framework extensível para jogos educacionais em Unity. Ele transforma observações do jogo em estimativas de aprendizagem e intervenções adaptativas, sem acoplar o jogo a um domínio educacional, algoritmo de domínio ou provedor de LLM específico.

A arquitetura preserva os elementos do esquema original — canais de entrada, interpretação, julgamento, domínio, adaptação, agentes especializados e canais de saída — e os converte em módulos substituíveis.

## 2. Escopo arquitetural

O sistema será distribuído em três partes:

1. **Unity SDK**: captura observações, mantém a integração com o jogo e executa intervenções.
2. **Orchestrator Backend**: processa observações, atualiza o modelo do estudante, decide a adaptação e coordena agentes.
3. **Serviços externos**: provedores de LLM e persistência de produção.

O backend será inicialmente um monólito modular em ASP.NET Core. Os limites entre módulos serão explícitos para permitir extração futura sem introduzir a complexidade operacional de microsserviços no início.

### Imagem consolidada

![High-Level Architecture do GameEducationAI](./HLA.svg)

## 3. Visão de alto nível

```mermaid
flowchart LR
    player["Jogador"] --> unityGame["Jogo Unity"]

    subgraph unityBoundary ["Unity SDK"]
        inputAdapters["Input adapters<br/>Chat, quiz e game events"]
        eventBuffer["Event buffer e session context"]
        transport["Transport client"]
        outputDispatcher["Output dispatcher"]
        outputAdapters["Output adapters<br/>Chat, quiz e level design"]

        inputAdapters --> eventBuffer
        eventBuffer --> transport
        transport --> outputDispatcher
        outputDispatcher --> outputAdapters
    end

    unityGame --> inputAdapters
    outputAdapters --> unityGame

    subgraph backendBoundary ["ASP.NET Core Orchestrator"]
        apiGateway["Observation API"]
        normalizer["Normalizer e router"]
        judge["Assessment judge"]
        mastery["Mastery manager"]
        adaptive["Adaptive policy"]
        agentCoordinator["Agent coordinator"]
        quizSelector["Quiz selector"]
        interventionBuilder["Intervention builder"]

        apiGateway --> normalizer
        normalizer --> judge
        judge --> mastery
        mastery --> adaptive
        adaptive --> agentCoordinator
        adaptive --> quizSelector
        agentCoordinator --> interventionBuilder
        quizSelector --> interventionBuilder
    end

    transport --> apiGateway
    interventionBuilder --> transport

    subgraph pluginBoundary ["Plugins e infraestrutura"]
        domainPlugin["Domain plugin<br/>KC ontology e item bank"]
        bktPlugin["Mastery plugin<br/>BKT padrão"]
        ucbPlugin["Policy plugin<br/>UCB1 padrão"]
        subfieldPlugins["Subfield agents"]
        llmProvider["LLM provider"]
        stateStore["State e memory stores"]
        telemetry["Audit e telemetry"]
    end

    domainPlugin --> normalizer
    domainPlugin --> quizSelector
    bktPlugin --> mastery
    ucbPlugin --> adaptive
    subfieldPlugins --> agentCoordinator
    llmProvider --> judge
    llmProvider --> agentCoordinator
    stateStore <--> mastery
    stateStore <--> agentCoordinator
    backendBoundary --> telemetry
```

## 4. Mapeamento do esquema original

| Bloco do esquema | Componente generalizado | Responsabilidade |
|---|---|---|
| 1. Input channels | Unity Input Adapters | Converter chat, quiz e ações específicas do jogo em observações canônicas. |
| 2. Event/chat interpreter | Normalizer e Router | Validar, serializar, enriquecer e encaminhar cada observação. |
| 3. LLM-as-judge | Assessment Judge | Produzir uma avaliação estruturada por componente de conhecimento, com evidência e confiança. |
| 4. BKT mastery manager | Mastery Manager | Atualizar o estado de domínio usando uma implementação de `IMasteryModel`. |
| 5. Adaptive system | Adaptive Policy e Quiz Selector | Escolher subcampo, estratégia, dificuldade e momento da intervenção. |
| 6. Subfield agents | Agent Coordinator e Agent Plugins | Executar agentes especializados com contexto e memória isolados. |
| 7. Output channels | Unity Output Adapters | Aplicar respostas, intervenções, quizzes e mudanças no design do nível. |

## 5. Fluxo principal

```mermaid
sequenceDiagram
    participant Game as Jogo Unity
    participant SDK as Unity SDK
    participant API as Observation API
    participant Judge as Assessment Judge
    participant Mastery as Mastery Manager
    participant Policy as Adaptive Policy
    participant Agent as Subfield Agent
    participant Output as Output Adapter

    Game->>SDK: Publica observação
    SDK->>SDK: Anexa session, player snapshot e event ID
    SDK->>API: Envia ObservationEnvelope
    API->>API: Valida, normaliza e torna idempotente
    API->>Judge: Solicita Assessment
    Judge-->>API: Evidência por KC, confiança e justificativa
    API->>Mastery: Atualiza MasteryState
    Mastery-->>Policy: Estado atualizado
    Policy->>Policy: Decide reagir, aguardar ou explorar
    alt Intervenção
        Policy->>Agent: Entrega contexto e objetivo
        Agent-->>API: Intervention proposta
        API-->>SDK: InterventionEnvelope
        SDK->>Output: Despacha por tipo
        Output->>Game: Executa efeito autorizado
    else Sem intervenção
        API-->>SDK: Acknowledgement
    end
```

### Política adaptativa do P8

O seletor padrão usa, para cada subárea `k`:

$$
k^* = \arg\max_k \left[(1 - m_k) +
C\sqrt{\frac{\ln(N + 1)}{n_k + 1}}\right]
$$

- `m_k`: probabilidade de domínio da subárea;
- `n_k`: quantidade de observações BKT da subárea para o jogador;
- `N`: total de observações BKT entre todas as subáreas;
- `C`: constante de exploração configurável, com padrão `1`.

O armazenamento padrão deriva `n_k` do `ObservationCount` do BKT. Uma subárea
sem estimativa de domínio começa com `m_k = 0` e `n_k = 0`. O seletor escolhe
`k*`, mas não determina quando agir. Essa decisão pertence a um
`IInterventionDecider`: `Llm` é o modo padrão alinhado ao P8 e
`MasteryThreshold` preserva o comportamento por limiar como opção configurável.

### Fluxo de quiz

Quando a decisão é `PresentQuiz`, `decision.SubfieldId` é obrigatório para o
`IQuizSelector`; o seletor só considera itens dessa subárea. Quando a Unity
devolve uma `QuizAnswer`, o pipeline desvia do `IAssessmentJudge` e usa
`IQuizAnswerGrader`. O gabarito permanece no backend: o cliente envia apenas
`ItemId` e `Answer`, e qualquer alegação de correção enviada pelo cliente é
ignorada.

## 6. Modelo conceitual compartilhado

- **ObservationEnvelope**: evento imutável com versão, sessão, jogador, timestamp, correlação e payload tipado.
- **PlayerSnapshot**: visão mínima do estado do jogo necessária para interpretar a observação.
- **KnowledgeComponent**: habilidade ou conceito definido pelo plugin de domínio.
- **Assessment**: evidência estruturada associada a um ou mais componentes de conhecimento.
- **MasteryState**: estimativa versionada do domínio do jogador.
- **AdaptiveDecision**: decisão auditável de intervir, esperar, explorar ou selecionar quiz.
- **AgentContext**: estado permitido, memória do subcampo, objetivo e restrições da intervenção.
- **InterventionEnvelope**: comando tipado que a Unity valida antes de executar.
- **QuizItem**: item independente da UI, associado a componentes de conhecimento e dificuldade.

Os contratos compartilhados não terão dependências de `UnityEngine`, ASP.NET ou SDKs de LLM.

## 7. Pontos de extensão

| Contrato | Implementação inicial | Extensão esperada |
|---|---|---|
| `IObservationMapper` | Mapeadores configurados pelo jogo | Novos tipos de evento e snapshots. |
| `IAssessmentJudge` | Juiz estruturado por LLM | Regras, modelos locais ou avaliação humana. |
| `IMasteryModel` | BKT | IRT, DKT ou modelos híbridos. |
| `IAdaptivePolicy` | UCB1 | Regras pedagógicas, contextual bandits ou RL. |
| `ISubfieldAgent` | Agente por subcampo | Novos domínios, personas e estratégias. |
| `IQuizSelector` | Faixa de dificuldade por domínio | Seletores adaptativos alternativos. |
| `ILLMProvider` | Adapter configurável | Provedores cloud ou modelos locais. |
| `IStateStore` | Armazenamento em memória | Banco relacional, documento ou cache. |
| `IInterventionHandler` | Handlers Unity por tipo | Efeitos específicos de cada jogo. |

## 8. Limites de confiança e segurança

- Chaves e chamadas de LLM permanecem no backend; nunca são distribuídas no build Unity.
- O jogo só executa tipos de intervenção previamente registrados e validados.
- Dados enviados ao backend obedecem minimização, consentimento e política de retenção configurável.
- Todo evento possui `eventId`; reenvios não repetem atualização de domínio ou intervenção.
- Toda decisão registra versão dos algoritmos, evidências, estado anterior e estado resultante.
- Falhas de rede ou LLM não bloqueiam o loop principal do jogo; o SDK usa timeout, buffer limitado e fallback.
- Conteúdo gerado passa por validação de schema e políticas antes de retornar ao jogador.

## 9. Implantação lógica

```mermaid
flowchart TB
    subgraph clientNode ["Dispositivo do jogador"]
        unityBuild["Unity build"]
        localBuffer["Buffer local limitado"]
        unityBuild <--> localBuffer
    end

    subgraph serverNode ["Ambiente confiável"]
        apiService["GameEducationAI API"]
        worker["Orchestration worker"]
        database["State database"]
        cache["Session e memory cache"]
        apiService --> worker
        worker <--> database
        worker <--> cache
    end

    subgraph externalNode ["Serviços externos"]
        llmApi["LLM API"]
        observability["Observability"]
    end

    unityBuild <-->|"HTTPS + JSON versionado"| apiService
    worker <-->|"Structured requests"| llmApi
    apiService --> observability
    worker --> observability
```

Para desenvolvimento, API, worker, estado em memória e provedor simulado podem executar em um único processo. Banco, cache e LLM real entram por configuração.

## 10. Princípios arquiteturais

1. **Domínio independente do jogo**: a semântica educacional entra por plugins e configuração.
2. **LLM atrás de contratos**: decisões essenciais não dependem diretamente de prompts ou fornecedores.
3. **Intervenções como comandos seguros**: o backend expressa intenção; a Unity controla a execução.
4. **Estado explícito e auditável**: domínio, memória e decisões são versionados e rastreáveis.
5. **Assíncrono por padrão**: nenhuma chamada remota bloqueia o frame principal.
6. **Defaults substituíveis**: BKT, UCB1 e LLM judge são referências, não restrições.
7. **Monólito modular primeiro**: simplicidade operacional com limites preparados para evolução.

## 11. Estrutura física proposta

```text
GameEducationAI/
├── docs/architecture/
├── unity/Packages/com.gameeducationai.framework/
│   ├── Runtime/
│   │   ├── Core/
│   │   ├── Input/
│   │   ├── Transport/
│   │   └── Output/
│   ├── Editor/
│   ├── Samples~/
│   └── Tests/
├── src/
│   ├── GameEducationAI.Contracts/
│   ├── GameEducationAI.Domain/
│   ├── GameEducationAI.Application/
│   ├── GameEducationAI.Infrastructure/
│   └── GameEducationAI.Api/
└── tests/
```

## 12. Critério de aprovação antes da implementação

A construção do esqueleto começa somente após validação destes pontos:

- fronteira Unity/backend;
- componentes e fluxo principal;
- contratos e pontos de extensão;
- modelo híbrido de implantação;
- regras de segurança, fallback e auditoria;
- correspondência entre o HLA e os sete blocos do esquema original.
