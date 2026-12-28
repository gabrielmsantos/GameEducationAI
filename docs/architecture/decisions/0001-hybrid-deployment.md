# ADR 0001: Implantação híbrida

## Status

Aceita.

## Decisão

O jogo executa o Unity SDK; avaliação, domínio, agentes, persistência e chamadas
de LLM executam em um backend confiável.

## Consequências

- chaves e prompts não entram no build do jogo;
- o loop de frames não depende de chamadas remotas síncronas;
- eventos e intervenções exigem protocolo versionado, idempotência e fallback;
- desenvolvimento local pode usar backend e stores no mesmo processo.
