# ADR 0004: Algoritmos e infraestrutura como plugins

## Status

Aceita.

## Decisão

BKT, UCB1 e julgamento por LLM são implementações padrão atrás de interfaces.
Stores, seleção de quiz, agentes por subcampo, mapeadores e provedor de LLM
também são substituíveis por injeção de dependência.

## Consequências

- jogos podem trocar modelos sem alterar o pipeline;
- testes usam implementações determinísticas e stores em memória;
- plugins devem respeitar contratos de cancelamento, auditoria e isolamento;
- o backend não incorpora condicionais específicas de um jogo ou domínio.
