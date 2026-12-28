# ADR 0006: Observações e decisão de intervenção do P8

## Status

Aceita.

## Contexto

A versão `0.1.1` alinhou a forma algébrica do score, mas interpretou `n_k` como
seleções da subárea, manteve `C = √2` e decidiu a intervenção por um limiar fixo
de domínio. No P8, `n_k` representa observações, `C = 1` e o LLM decide quando
agir.

## Decisão

- `n_k` é o `ObservationCount` do BKT para a subárea `k`.
- `N` é a soma dos `ObservationCount` das subáreas candidatas.
- O valor padrão de `C` é `1`, podendo ser alterado por configuração.
- O UCB seleciona somente `k*`; ele não escolhe a ação.
- `IInterventionDecider` decide entre `Wait`, `Intervene` e `PresentQuiz`.
- O modo padrão é `Llm`.
- `MasteryThreshold` permanece disponível como modo configurável de
  compatibilidade.

## Configuração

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

`MasteryThreshold` só é lido quando `InterventionMode` possui esse valor.

## Consequências

- o estado necessário ao score já é mantido pelo BKT;
- eventos idempotentes não duplicam observações;
- trocar o mecanismo de intervenção não altera o seletor de subárea;
- o modo `Llm` exige um `ILLMProvider` funcional;
- `NoOpLlmProvider` resulta com segurança em `Wait`.
