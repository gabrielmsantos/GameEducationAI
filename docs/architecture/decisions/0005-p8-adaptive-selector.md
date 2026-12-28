# ADR 0005: Estado e fórmula do seletor adaptativo P8

## Status

Substituída pela ADR 0006.

## Contexto

A implementação `0.1.0` devolvia zero para todas as contagens do armazenamento
em memória e usava a forma clássica de UCB1 baseada em recompensa média. Isso
não correspondia ao seletor descrito no P8 e, em empates, repetia a primeira
subárea em ordem alfabética.

## Decisão

O score padrão passa a ser:

```text
(1 - m_k) + C * sqrt(ln(N + 1) / (n_k + 1))
```

O armazenamento mantém `n_k` por jogador e subárea. `N` é a soma dessas
contagens e `m_k` é a probabilidade de domínio associada ao mesmo identificador
de subárea. A contagem é incrementada após uma decisão não `Wait` ser auditada
com sucesso. Eventos duplicados não incrementam o estado.

## Consequências

- subáreas de menor domínio recebem prioridade pedagógica;
- o termo de exploração favorece subáreas menos selecionadas;
- braços não explorados não recebem score infinito;
- stores persistentes devem implementar incremento atômico por jogador;
- identificadores de subárea e de domínio precisam ser alinhados ou mapeados
  pelo plugin de domínio.
