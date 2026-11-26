using Microsoft.JSInterop;

using MyPlants.Businesses;

namespace MyPlants.Tests.Businesses;

public class CloudErrorClassifierTests
{
    [Theory]
    [InlineData("[cloud:network] TypeError: Failed to fetch", CloudErrorKind.Network)]
    [InlineData("[cloud:auth] JWT expired", CloudErrorKind.Auth)]
    [InlineData("[cloud:rls] new row violates row-level security policy", CloudErrorKind.Rls)]
    [InlineData("[cloud:unknown] column x does not exist", CloudErrorKind.Unknown)]
    public void A_tagged_JavaScript_error_has_the_type_of_its_tag(string message, CloudErrorKind expected)
    {
        Assert.Equal(expected, CloudErrorClassifier.Classify(new JSException(message)));
    }

    // Blazor ajoute la trace JavaScript après le message, et certains navigateurs un préfixe « Error: ».
    [Fact]
    public void The_tag_is_found_even_with_a_prefix_and_a_stack_trace()
    {
        var exception = new JSException("Error: [cloud:network] Failed to fetch\n    at run (cloudErrors.js:80:5)");

        Assert.True(CloudErrorClassifier.IsNetworkError(exception));
    }

    // A6 : ni un texte qui parle de réseau, ni une JSException quelconque ne sont une panne réseau.
    [Theory]
    [InlineData("Le client Supabase n'est pas initialisé.")]
    [InlineData("supabase network offline 503")]
    [InlineData("Failed to fetch")]
    [InlineData("")]
    public void An_untagged_JavaScript_error_is_unknown(string message)
    {
        var exception = new JSException(message);

        Assert.Equal(CloudErrorKind.Unknown, CloudErrorClassifier.Classify(exception));
        Assert.False(CloudErrorClassifier.IsNetworkError(exception));
    }

    [Fact]
    public void An_HTTP_request_failure_is_a_network_error()
    {
        Assert.True(CloudErrorClassifier.IsNetworkError(new HttpRequestException("connexion refusée")));
    }

    [Theory]
    [InlineData("network")]
    [InlineData("offline")]
    [InlineData("503")]
    public void Other_exceptions_are_unknown_whatever_their_message(string message)
    {
        var exception = new InvalidOperationException(message);

        Assert.Equal(CloudErrorKind.Unknown, CloudErrorClassifier.Classify(exception));
    }
}
