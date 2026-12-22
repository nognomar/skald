# SKALD

SKALD is an in-house game engine built in C# on .NET, targeting .NET 11 for both the engine core and gameplay code. It is designed around the needs of our own games rather than as a general-purpose engine for every possible use case.

## Engineering principles

- Build what our games actually need. Avoid speculative features and premature abstractions.
- Keep the architecture modular and maintainable without unnecessarily coupling engine systems to a specific game.
- Favor modern .NET capabilities, including Native AOT where appropriate.
- Optimize based on correctness tests and representative benchmarks, not assumptions. Use unsafe code when required for native interoperability or when its performance benefits are demonstrated.

SKALD is in the early stages of development.

## Development

- [Roadmap](docs/roadmap.md)
- [First Triangle milestone](docs/milestones/first-triangle.md)
- [Architecture decision records](docs/decisions/README.md)
- [Vulkan rendering bootstrap and development setup](src/Rendering/Skald.Rendering.Vulkan/README.md)
- [Logging](src/Logging/Skald.Logging/README.md)

Run the maintained tests from the repository root with `dotnet test --solution SKALD.slnx`; see [ADR 0013](docs/decisions/0013-testing-framework.md).
