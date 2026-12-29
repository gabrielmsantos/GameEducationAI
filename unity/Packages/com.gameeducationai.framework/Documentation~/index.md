# Game Education AI integration

## Set up the scene

1. Create a `GameEducationAISettings` asset and set the backend URL.
2. Add `InterventionDispatcher`, `GameEducationAIClient` and
   `GameObservationPublisher` to a GameObject.
3. Assign the settings and component references in the Inspector.
4. Call `SetIdentity(sessionId, playerId)` before publishing observations.

## Publish observations

```csharp
publisher.PublishChat("Why does diversification reduce risk?");

publisher.PublishQuizAnswer(
    "risk-return-01",
    "Diversification");
```

Gameplay events accept a JSON payload and an optional `PlayerSnapshot`:

```csharp
publisher.PublishGameEvent(payloadJson, snapshot);
```

## Handle interventions

Implement `IInterventionHandler`, add the component to the scene and register
it in the dispatcher's **Handlers** list.

```csharp
public sealed class ChatHandler : MonoBehaviour, IInterventionHandler
{
    public InterventionKind Kind => InterventionKind.ChatResponse;

    public void Handle(InterventionEnvelope intervention)
    {
        Debug.Log(intervention.PayloadJson);
    }
}
```

The backend proposes an intervention; the Unity game remains responsible for
validating and executing it.

## Development limitation

The reference backend uses `NoOpLlmProvider` by default. Register a real
`ILLMProvider` or another `IAssessmentJudge` to produce adaptive interventions.

The default adaptive selector uses the P8 score
`(1 - m_k) + C * sqrt(ln(N + 1) / (n_k + 1))`. Subfield IDs must match their
mastery IDs unless a domain plugin supplies an explicit mapping. `n_k` is the
BKT observation count, `N` is the total observation count and the default
value of `C` is `1`.

The backend configuration decides when to act:

```json
{
  "GameEducationAI": {
    "Adaptive": {
      "Exploration": 1.0,
      "InterventionMode": "Llm",
      "MasteryThreshold": 0.7
    }
  }
}
```

Use `Llm` for the P8 behavior. Use `MasteryThreshold` when a deterministic
fallback is preferred.

Configure the trusted quiz catalog in the backend:

```json
{
  "GameEducationAI": {
    "QuizItems": [
      {
        "ItemId": "risk-return-01",
        "KnowledgeComponentId": "risk-return",
        "Prompt": "Which technique reduces concentration risk?",
        "Difficulty": 0.4,
        "AcceptedAnswers": ["Diversification"]
      }
    ]
  }
}
```

UCB chooses the subfield and the selector only considers quiz items from that
subfield. Unity sends the item ID and answer; the backend grades it against
`AcceptedAnswers` without calling the LLM. Client-provided correctness is never
trusted.

For the full guide, see the repository document
`docs/guides/UNITY_PROJECT_INTEGRATION.md`.
