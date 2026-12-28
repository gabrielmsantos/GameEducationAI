# ADR 0003: Contratos C# compartilhados

## Status

Aceita.

## Decisão

Os DTOs canônicos vivem no Unity Package e são compilados pelo projeto
`GameEducationAI.Contracts` em `netstandard2.1`. Eles usam campos serializáveis,
listas em vez de dicionários e payloads JSON tipados externamente.

## Consequências

- Unity e backend usam a mesma definição de protocolo;
- contratos não podem depender de `UnityEngine`, ASP.NET ou fornecedores;
- a API preserva nomes de campos e habilita serialização de campos;
- mudanças incompatíveis exigem uma nova `SchemaVersion`.
