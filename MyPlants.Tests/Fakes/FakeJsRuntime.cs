using Microsoft.JSInterop;

namespace MyPlants.Tests.Fakes;

/// <summary>
/// Environnement JavaScript factice : chaque appel réussit tout de suite, sans rien faire,
/// et son nom est mémorisé. Suffit pour les services dont le JavaScript n'est qu'un détail.
/// </summary>
public sealed class FakeJsRuntime : IJSRuntime
{
    public List<string> Calls { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Calls.Add(identifier);

        return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
