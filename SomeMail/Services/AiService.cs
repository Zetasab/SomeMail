using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace SomeMail.Services;

public class AiException(string message, Exception? inner = null) : Exception(message, inner);

// 400: la petición no le gusta al modelo (p. ej. un ajuste de razonamiento que ese modelo no admite)
public sealed class AiBadRequestException(string message) : AiException(message);

// Genera texto con el proveedor elegido. Nunca envía correos: solo devuelve el texto.
public static class AiService
{
    private const int MaxOutputTokens = 16000;

    // Modelos de Claude que admiten el respaldo automático si el primero rechaza la petición
    private static readonly HashSet<string> ClaudeFallbackModels =
        ["claude-fable-5-2", "claude-fable-5-1", "claude-opus-5-5", "claude-opus-5", "claude-sonnet-5-5"];

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(3) };

    public static async Task<string> GenerateAsync(
        AiProvider provider, string apiKey, string model, string system, string prompt, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiException(Loc.Get("Ai.NoKey"));
        }

        model = string.IsNullOrWhiteSpace(model) ? AiProviders.GetDefaultModel(provider) : model.Trim();
        return provider switch
        {
            AiProvider.Claude => await ClaudeAsync(apiKey, model, system, prompt, ct),
            AiProvider.OpenAI => await OpenAIAsync(apiKey, model, system, prompt, ct),
            AiProvider.Gemini => await GeminiAsync(apiKey, model, system, prompt, ct),
            AiProvider.Grok => await ChatCompletionsAsync("https://api.x.ai/v1/chat/completions", "max_tokens", apiKey, model, system, prompt, ct),
            AiProvider.Groq => await ChatCompletionsAsync("https://api.groq.com/openai/v1/chat/completions", "max_completion_tokens", apiKey, model, system, prompt, ct),
            _ => throw new AiException(Loc.Get("Ai.NoProvider")),
        };
    }

    private static async Task<string> ClaudeAsync(string apiKey, string model, string system, string prompt, CancellationToken ct)
    {
        var client = new AnthropicClient { ApiKey = apiKey };
        var useFallback = ClaudeFallbackModels.Contains(model);
        // Si el modelo rechaza la petición, el servidor prueba con el modelo de respaldo recomendado
        var parameters = useFallback
            ? new MessageCreateParams
            {
                Model = model,
                MaxTokens = MaxOutputTokens,
                System = system,
                Messages = [new BetaUserMessageParam { Content = prompt }],
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
            }
            : new MessageCreateParams
            {
                Model = model,
                MaxTokens = MaxOutputTokens,
                System = system,
                Messages = [new BetaUserMessageParam { Content = prompt }],
            };

        try
        {
            var response = await client.Beta.Messages.Create(parameters, ct);
            if (response.StopReason == "refusal")
            {
                throw new AiException(Loc.Get("Ai.Refused"));
            }

            var text = new StringBuilder();
            foreach (var block in response.Content)
            {
                if (block.TryPickText(out BetaTextBlock? t))
                {
                    text.Append(t.Text);
                }
            }

            return text.ToString().Trim();
        }
        catch (AnthropicUnauthorizedException ex)
        {
            throw new AiException(Loc.Get("Ai.BadKey"), ex);
        }
        catch (AnthropicNotFoundException ex)
        {
            throw new AiException(Loc.Format("Ai.BadModel", model), ex);
        }
        catch (AnthropicRateLimitException ex)
        {
            throw new AiException(Loc.Get("Ai.RateLimit"), ex);
        }
        catch (AnthropicIOException ex)
        {
            throw new AiException(Loc.Get("Ai.Network"), ex);
        }
        catch (AnthropicServiceException ex)
        {
            throw new AiException(Loc.Format("Ai.Failed", ex.Message), ex);
        }
    }

    // API Responses de OpenAI
    private static async Task<string> OpenAIAsync(string apiKey, string model, string system, string prompt, CancellationToken ct)
    {
        JsonNode json;
        try
        {
            json = await OpenAIRequestAsync(apiKey, model, system, prompt, lowReasoning: true, ct);
        }
        catch (AiBadRequestException)
        {
            // Modelo sin razonamiento configurable: se repite sin ese ajuste
            json = await OpenAIRequestAsync(apiKey, model, system, prompt, lowReasoning: false, ct);
        }

        var text = new StringBuilder();
        foreach (var item in json["output"]?.AsArray() ?? [])
        {
            if (item?["type"]?.GetValue<string>() != "message")
            {
                continue;
            }

            foreach (var part in item["content"]?.AsArray() ?? [])
            {
                if (part?["type"]?.GetValue<string>() == "output_text")
                {
                    text.Append(part["text"]?.GetValue<string>());
                }
                else if (part?["type"]?.GetValue<string>() == "refusal")
                {
                    throw new AiException(Loc.Get("Ai.Refused"));
                }
            }
        }

        return text.ToString().Trim();
    }

    // Un correo no necesita razonar mucho: con razonamiento bajo responde bastante antes
    private static async Task<JsonNode> OpenAIRequestAsync(
        string apiKey, string model, string system, string prompt, bool lowReasoning, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["instructions"] = system,
            ["input"] = prompt,
            ["max_output_tokens"] = MaxOutputTokens,
        };
        if (lowReasoning)
        {
            body["reasoning"] = new JsonObject { ["effort"] = "low" };
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return await SendAsync(request, model, ct);
    }

    private static async Task<string> GeminiAsync(string apiKey, string model, string system, string prompt, CancellationToken ct)
    {
        JsonNode json;
        try
        {
            json = await GeminiRequestAsync(apiKey, model, system, prompt, lowThinking: true, ct);
        }
        catch (AiBadRequestException)
        {
            // Modelos que no admiten thinkingLevel (p. ej. la familia 2.5): se repite sin ese ajuste
            json = await GeminiRequestAsync(apiKey, model, system, prompt, lowThinking: false, ct);
        }

        var candidate = json["candidates"]?.AsArray().FirstOrDefault();
        if (candidate is null)
        {
            throw new AiException(Loc.Get("Ai.Refused"));
        }

        var text = new StringBuilder();
        foreach (var part in candidate["content"]?["parts"]?.AsArray() ?? [])
        {
            // Las partes de razonamiento vienen marcadas con "thought"
            if (part?["thought"]?.GetValue<bool>() != true)
            {
                text.Append(part?["text"]?.GetValue<string>());
            }
        }

        return text.ToString().Trim();
    }

    // Por defecto los Gemini 3 piensan a nivel medio o alto, y eso es lo que más tarda; para un correo basta con "low"
    private static async Task<JsonNode> GeminiRequestAsync(
        string apiKey, string model, string system, string prompt, bool lowThinking, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = system }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = prompt }),
            }),
        };
        if (lowThinking)
        {
            body["generationConfig"] = new JsonObject
            {
                ["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "low" },
            };
        }

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", apiKey);
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return await SendAsync(request, model, ct);
    }

    // Grok (xAI) y Groq: APIs compatibles con Chat Completions de OpenAI
    private static async Task<string> ChatCompletionsAsync(
        string url, string maxTokensField, string apiKey, string model, string system, string prompt, CancellationToken ct)
    {
        JsonNode json;
        try
        {
            json = await ChatCompletionsRequestAsync(url, maxTokensField, apiKey, model, system, prompt, lowReasoning: true, ct);
        }
        catch (AiBadRequestException)
        {
            // Modelo sin razonamiento configurable: se repite sin ese ajuste
            json = await ChatCompletionsRequestAsync(url, maxTokensField, apiKey, model, system, prompt, lowReasoning: false, ct);
        }

        var message = json["choices"]?[0]?["message"];
        if (message?["refusal"] is JsonValue refusal && refusal.TryGetValue<string>(out var reason) && reason.Length > 0)
        {
            throw new AiException(Loc.Get("Ai.Refused"));
        }

        return (message?["content"] is JsonValue content && content.TryGetValue<string>(out var text) ? text : "").Trim();
    }

    private static async Task<JsonNode> ChatCompletionsRequestAsync(
        string url, string maxTokensField, string apiKey, string model, string system, string prompt, bool lowReasoning, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = prompt },
            },
        };
        body[maxTokensField] = MaxOutputTokens;
        if (lowReasoning)
        {
            body["reasoning_effort"] = "low";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return await SendAsync(request, model, ct);
    }

    private static async Task<JsonNode> SendAsync(HttpRequestMessage request, string model, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AiException(Loc.Get("Ai.Network"), ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AiException(Loc.Get("Ai.Network"), ex);
        }

        using (response)
        {
            var content = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new AiException(Loc.Get("Ai.BadKey")),
                    HttpStatusCode.NotFound => new AiException(Loc.Format("Ai.BadModel", model)),
                    HttpStatusCode.TooManyRequests => new AiException(Loc.Get("Ai.RateLimit")),
                    HttpStatusCode.BadRequest => new AiBadRequestException(Loc.Format("Ai.Failed", ErrorMessage(content) ?? "HTTP 400")),
                    _ => new AiException(Loc.Format("Ai.Failed", ErrorMessage(content) ?? $"HTTP {(int)response.StatusCode}")),
                };
            }

            try
            {
                return JsonNode.Parse(content) ?? throw new AiException(Loc.Format("Ai.Failed", "empty response"));
            }
            catch (JsonException ex)
            {
                throw new AiException(Loc.Format("Ai.Failed", "invalid response"), ex);
            }
        }
    }

    // OpenAI y Gemini devuelven {"error": {"message": "..."}}; Gemini usa 400 también para una clave mala.
    // xAI puede devolver el error como texto: {"error": "..."}
    private static string? ErrorMessage(string content)
    {
        try
        {
            var error = JsonNode.Parse(content)?["error"];
            return error is JsonValue value && value.TryGetValue<string>(out var text)
                ? text
                : error?["message"]?.GetValue<string>();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
