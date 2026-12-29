# Usando o GameEducationAI em um novo projeto Unity

Este guia mostra como instalar o framework, conectar uma cena Unity ao backend,
publicar observações do jogador e executar intervenções retornadas pelo sistema.

## 1. Pré-requisitos

- Unity 2022.3 LTS ou superior;
- backend GameEducationAI acessível pela aplicação Unity;
- .NET SDK 8 para executar o backend;
- repositório do framework disponível localmente.

> O backend inicial registra `NoOpLlmProvider`. Ele aceita observações, mas não
> produz evidências ou intervenções até que um provedor real de LLM ou outro
> `IAssessmentJudge` seja configurado.

## 2. Iniciar o backend

Na raiz do repositório GameEducationAI:

```bash
dotnet run --project src/GameEducationAI.Api
```

Confirme o endereço mostrado no terminal e teste:

```bash
curl http://localhost:5000/health
```

Resposta esperada:

```json
{
  "status": "ok"
}
```

Se o backend estiver usando outra porta, utilize esse endereço ao criar o asset
de configuração na Unity.

### Configurar seleção e intervenção

Em `src/GameEducationAI.Api/appsettings.json`, a configuração alinhada ao P8 é:

```json
{
  "GameEducationAI": {
    "Adaptive": {
      "Exploration": 1.0,
      "InterventionMode": "Llm",
      "MasteryThreshold": 0.7
    },
    "QuizItems": [
      {
        "ItemId": "risk-return-01",
        "KnowledgeComponentId": "risk-return",
        "Prompt": "Qual técnica reduz o risco por concentração?",
        "Difficulty": 0.4,
        "AcceptedAnswers": [
          "Diversificação",
          "Diversificacao"
        ]
      }
    ]
  }
}
```

- `Exploration`: constante `C` do seletor; o padrão do P8 é `1`.
- `InterventionMode: Llm`: o LLM escolhe entre aguardar, intervir ou mostrar
  um quiz.
- `InterventionMode: MasteryThreshold`: usa o limiar determinístico informado
  em `MasteryThreshold`.

No score P8, `n_k` é o número de observações BKT da subárea e `N` é o total de
observações das subáreas candidatas. O modo `Llm` precisa de um
`ILLMProvider` real; com `NoOpLlmProvider`, a decisão segura é `Wait`.

`QuizItems` é o catálogo confiável do backend. O UCB escolhe a subárea e o
seletor considera apenas perguntas cujo `KnowledgeComponentId` corresponde a
ela. As respostas são comparadas com `AcceptedAnswers`, ignorando maiúsculas,
minúsculas e espaços nas pontas. O jogo não recebe o gabarito.

## 3. Instalar o Unity Package

No novo projeto Unity:

1. Abra **Window > Package Manager**.
2. Clique no botão **+**.
3. Selecione **Add package from disk...**.
4. Escolha o arquivo:

```text
GameEducationAI/unity/Packages/com.gameeducationai.framework/package.json
```

Após a importação, o pacote **Game Education AI** aparecerá no Package Manager.

### Instalação pelo `manifest.json`

Como alternativa, adicione uma referência local em
`Packages/manifest.json` do projeto:

```json
{
  "dependencies": {
    "com.gameeducationai.framework": "file:/caminho/absoluto/GameEducationAI/unity/Packages/com.gameeducationai.framework"
  }
}
```

Para equipes, prefira futuramente uma versão Git ou um registry UPM em vez de
um caminho absoluto local.

## 4. Criar a configuração

1. Na janela **Project**, clique com o botão direito.
2. Selecione **Create > Game Education AI > Settings**.
3. Nomeie o asset como `GameEducationAISettings`.
4. Configure:

| Campo | Uso |
|---|---|
| Service URL | URL base do backend, sem `/v1/observations`. |
| Timeout Seconds | Limite de cada chamada HTTP. |
| Buffer Limit | Quantidade máxima de observações pendentes em memória. |
| Data Collection Enabled | Habilita ou bloqueia o envio de dados. |

Durante testes no Unity Editor, o valor padrão é:

```text
http://localhost:5000
```

Em um celular ou console, `localhost` aponta para o próprio dispositivo. Use o
IP da máquina que executa o backend ou um endereço HTTPS acessível pela rede.

## 5. Configurar a cena

Crie um GameObject chamado `GameEducationAI` e adicione estes componentes:

1. `InterventionDispatcher`;
2. `GameEducationAIClient`;
3. `GameObservationPublisher`.

No Inspector:

1. Arraste o asset `GameEducationAISettings` para o campo **Settings** do
   `GameEducationAIClient`.
2. Arraste o `InterventionDispatcher` para o campo
   **Intervention Dispatcher** do cliente.
3. Arraste o `GameEducationAIClient` para o campo **Client** do publisher.
4. Deixe `Session Id` e `Player Id` vazios caso sejam definidos pelo sistema de
   login ou sessão em tempo de execução.

Se o GameObject precisar sobreviver à troca de cenas, use um bootstrap próprio
com `DontDestroyOnLoad`.

## 6. Identificar sessão e jogador

Antes de publicar qualquer observação, defina identificadores estáveis:

```csharp
using GameEducationAI.Unity;
using UnityEngine;

public sealed class EducationSessionBootstrap : MonoBehaviour
{
    [SerializeField]
    private GameObservationPublisher publisher;

    private void Start()
    {
        var sessionId = System.Guid.NewGuid().ToString("N");
        var playerId = PlayerPrefs.GetString("PlayerId", "anonymous-player");

        publisher.SetIdentity(sessionId, playerId);
    }
}
```

- `sessionId`: identifica uma sessão de jogo.
- `playerId`: identifica o estudante entre sessões.

Evite enviar nome, e-mail ou outros dados pessoais como identificador.

## 7. Publicar observações

### Evento de jogo

Os payloads devem ser serializados como JSON:

```csharp
using System;
using GameEducationAI.Unity;
using UnityEngine;

public sealed class ShopController : MonoBehaviour
{
    [Serializable]
    private sealed class PurchaseEvent
    {
        public string ItemId;
        public int Price;
        public string PaymentMethod;
    }

    [SerializeField]
    private GameObservationPublisher publisher;

    public void ConfirmPurchase(string itemId, int price, string paymentMethod)
    {
        var payload = JsonUtility.ToJson(
            new PurchaseEvent
            {
                ItemId = itemId,
                Price = price,
                PaymentMethod = paymentMethod
            });

        publisher.PublishGameEvent(payload);
    }
}
```

### Mensagem de chat

```csharp
publisher.PublishChat("Por que investir por mais tempo reduz o risco?");
```

### Resposta de quiz

```csharp
publisher.PublishQuizAnswer(
    itemId: "risk-return-01",
    answer: "Diversificação");
```

A Unity envia somente a resposta. O backend usa o gabarito de `QuizItems` para
corrigi-la e não chama o LLM nesse fluxo. Não envie nem confie em um
`isCorrect` calculado pelo cliente.

### Incluir um snapshot do jogador

Use somente o estado necessário para interpretar o evento:

```csharp
using GameEducationAI.Contracts;

var snapshot = new PlayerSnapshot();
snapshot.Metrics.Add(
    new NumericMetric
    {
        Key = "balance",
        Value = 1250
    });
snapshot.Properties.Add(
    new KeyValueEntry
    {
        Key = "current-zone",
        Value = "investment-bank"
    });

publisher.PublishGameEvent(payload, snapshot);
```

O cliente adiciona automaticamente `EventId`, `CorrelationId` e timestamp.

## 8. Receber intervenções

Cada tipo de saída precisa de um componente que implemente
`IInterventionHandler`.

Exemplo de resposta de chat:

```csharp
using System;
using GameEducationAI.Contracts;
using GameEducationAI.Unity;
using UnityEngine;

public sealed class ChatResponseHandler :
    MonoBehaviour,
    IInterventionHandler
{
    [Serializable]
    private sealed class ChatPayload
    {
        public string message;
    }

    public InterventionKind Kind => InterventionKind.ChatResponse;

    public void Handle(InterventionEnvelope intervention)
    {
        var payload = JsonUtility.FromJson<ChatPayload>(
            intervention.PayloadJson);

        if (payload != null)
        {
            ShowMessage(payload.message);
        }
    }

    private void ShowMessage(string message)
    {
        Debug.Log($"Tutor: {message}");
        // Atualize aqui a UI de diálogo do jogo.
    }
}
```

Depois de adicionar o componente a um GameObject:

1. selecione o GameObject que contém o `InterventionDispatcher`;
2. aumente o tamanho da lista **Handlers**;
3. arraste o componente `ChatResponseHandler` para a lista.

O dispatcher registra os handlers durante `Awake`. Configure a lista antes de
iniciar a cena.

Repita o padrão para:

- `ProactiveChat`;
- `LevelAdaptation`;
- `QuizItem`.

Cada handler deve validar o payload antes de alterar o estado do jogo. O backend
expressa a intenção; a Unity mantém a autoridade sobre a execução.

## 9. Observar falhas e repetir envios

O cliente expõe eventos para telemetria e diagnóstico:

```csharp
using GameEducationAI.Unity;
using UnityEngine;

public sealed class EducationTransportMonitor : MonoBehaviour
{
    [SerializeField]
    private GameEducationAIClient client;

    private void OnEnable()
    {
        client.TransportFailed += HandleFailure;
        client.InterventionReceived += HandleIntervention;
    }

    private void OnDisable()
    {
        client.TransportFailed -= HandleFailure;
        client.InterventionReceived -= HandleIntervention;
    }

    private void HandleFailure(string error)
    {
        Debug.LogWarning($"GameEducationAI indisponível: {error}");
    }

    private void HandleIntervention(
        GameEducationAI.Contracts.InterventionEnvelope intervention)
    {
        Debug.Log($"Intervenção recebida: {intervention.Kind}");
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            client.RetryPending();
        }
    }
}
```

O buffer atual:

- existe somente em memória;
- descarta os eventos mais antigos ao alcançar o limite;
- mantém o primeiro evento quando ocorre uma falha;
- não bloqueia o frame principal;
- precisa de `RetryPending()` para uma nova tentativa após a falha.

## 10. Teste mínimo da integração

1. Inicie o backend.
2. Abra a cena Unity.
3. Confirme que `Service URL` aponta para o backend.
4. Defina `sessionId` e `playerId`.
5. Publique um evento.
6. Observe o console do backend e o evento `TransportFailed`.
7. Confirme que `PendingCount` retorna a zero após uma resposta HTTP válida.

Para testar somente o lado Unity sem um LLM real, invoque o dispatcher:

```csharp
dispatcher.Dispatch(
    new InterventionEnvelope
    {
        InterventionId = "local-test",
        Kind = InterventionKind.ChatResponse,
        PayloadJson = "{\"message\":\"Intervenção local funcionando.\"}"
    });
```

## 11. Problemas comuns

### `Publish...` retorna `false`

Verifique:

- referência do `GameEducationAIClient` no publisher;
- `sessionId` e `playerId`;
- asset de settings no cliente;
- `Data Collection Enabled`.

### O backend responde, mas nenhuma intervenção aparece

O backend inicial usa `NoOpLlmProvider`, portanto o assessment não contém
evidências. Configure um `ILLMProvider`, um juiz determinístico ou um plugin de
domínio para ativar o pipeline adaptativo.

### O handler não é executado

Verifique se:

- o componente está na lista **Handlers**;
- `Kind` coincide com o tipo recebido;
- o componente estava ativo durante `Awake`;
- o JSON usa os mesmos nomes de campos esperados pelo payload.

### Funciona no Editor, mas não no dispositivo

- substitua `localhost` por um endereço acessível;
- confirme firewall e conectividade;
- use HTTPS em produção;
- configure as permissões e políticas de transporte da plataforma;
- não exponha diretamente um backend de desenvolvimento na internet.

## 12. Checklist para produção

- usar HTTPS e autenticar cada instalação ou sessão;
- implementar consentimento e retenção de dados;
- substituir stores em memória por persistência;
- registrar um provedor real para `ILLMProvider`;
- validar e moderar conteúdo gerado;
- configurar domínio, componentes de conhecimento e agentes;
- adicionar telemetria sem dados pessoais desnecessários;
- persistir eventos pendentes quando perda de dados não for aceitável;
- testar timeouts e modo offline em cada plataforma alvo.
