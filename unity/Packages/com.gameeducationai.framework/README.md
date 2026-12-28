# Game Education AI

Unity SDK for adaptive educational games. It publishes chat, quiz and gameplay
observations to the GameEducationAI backend and dispatches typed interventions
back to the game.

## Requirements

- Unity 2022.3 or newer
- A running GameEducationAI ASP.NET Core backend

## Install

Install this package from a Git URL, tarball, registry, or local
`package.json`. Then:

1. Create **Game Education AI > Settings**.
2. Add `GameEducationAIClient`, `GameObservationPublisher` and
   `InterventionDispatcher` to a scene.
3. Configure the service URL and player/session identity.
4. Register one `IInterventionHandler` for each output type used by the game.

See [Documentation](Documentation~/index.md) for a complete integration guide.

## License

Apache-2.0. See [LICENSE.md](LICENSE.md).
