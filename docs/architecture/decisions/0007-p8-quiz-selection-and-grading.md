# ADR 0007: Seleção e correção de quiz do P8

## Status

Aceita.

## Contexto

Até `0.1.2`, o UCB selecionava uma subárea, mas o seletor de quiz ignorava essa
escolha e procurava novamente a menor estimativa de domínio. Respostas de quiz
também passavam pelo juiz LLM e o payload Unity permitia informar `IsCorrect`.

## Decisão

- `IQuizSelector.SelectAsync` recebe explicitamente `subfieldId`.
- O seletor filtra itens pela subárea escolhida pelo UCB.
- `QuizAnswer` desvia do `IAssessmentJudge` para `IQuizAnswerGrader`.
- O gabarito e as respostas aceitas permanecem no backend.
- `QuizAnswerPayload` contém apenas `ItemId` e `Answer`.
- O campo legado `IsCorrect`, quando presente no JSON, é ignorado.
- Itens desconhecidos ou sem gabarito não geram uma observação BKT válida.

## Consequências

- seleção de subárea e escolha da pergunta formam uma única decisão coerente;
- o cliente não pode declarar que uma resposta está correta;
- respostas de quiz não consomem chamadas de LLM;
- jogos devem configurar o catálogo e os gabaritos no backend;
- seletores e corretores persistentes podem substituir a implementação em
  memória pelas interfaces `IQuizSelector` e `IQuizAnswerGrader`.
