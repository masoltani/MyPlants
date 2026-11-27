using Microsoft.JSInterop;

namespace MyPlants.Tests.Fakes;

/// <summary>
/// Environnement JavaScript dont chaque fonction se programme : une valeur de retour ou une exception.
/// Sans programmation, un appel réussit sans rien renvoyer. Tous les appels sont mémorisés avec leurs arguments.
/// </summary>
public sealed class ScriptedJsRuntime : IJSRuntime
{
    public List<(string Identifier, object?[] Args)> Calls { get; } = [];

    /// <summary>Réponse de chaque fonction : reçoit les arguments, renvoie la valeur ou lève l'exception voulue.</summary>
    public Dictionary<string, Func<object?[], object?>> Handlers { get; } = [];

    public int CountOf(string identifier) => Calls.Count(call => call.Identifier == identifier);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        var arguments = args ?? [];
        Calls.Add((identifier, arguments));

        if (!Handlers.TryGetValue(identifier, out var handler))
            return ValueTask.FromResult(default(TValue)!);

        try
        {
            var result = handler(arguments);

            return ValueTask.FromResult(result is null ? default! : (TValue)result);
        }
        catch (Exception ex)
        {
            return ValueTask.FromException<TValue>(ex);
        }
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
