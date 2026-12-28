# ADR 0002: Monólito modular no backend

## Status

Aceita.

## Decisão

O backend começa como monólito modular ASP.NET Core com projetos separados para
Contracts, Domain, Application, Infrastructure e API.

## Consequências

- Domain e Application não dependem de ASP.NET, Unity ou SDK de LLM;
- a implantação inicial permanece simples;
- interfaces constituem limites extraíveis caso escala ou isolamento justifiquem
  serviços separados no futuro;
- comunicação interna permanece em processo até existir evidência para mudar.
