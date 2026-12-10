namespace SomeMail.Services;

public enum AiProvider
{
    None,
    Claude,
    OpenAI,
    Gemini,
    Grok,
    Groq,
}

// Claude se puede usar por la API (pago por uso) o por claude.ai con tu suscripción, copiando y pegando
public enum ClaudeConnection
{
    Api,
    Web,
}

public static class AiProviders
{
    public static string GetDisplayName(AiProvider provider) => provider switch
    {
        AiProvider.Claude => "Claude",
        AiProvider.OpenAI => "ChatGPT",
        AiProvider.Gemini => "Gemini",
        AiProvider.Grok => "Grok",
        AiProvider.Groq => "Groq",
        _ => "",
    };

    // Modelos por defecto (diciembre de 2026); se pueden cambiar en Configuración
    public static string GetDefaultModel(AiProvider provider) => provider switch
    {
        AiProvider.Claude => "claude-opus-5-5",
        AiProvider.OpenAI => "gpt-6.2-sol",
        AiProvider.Gemini => "gemini-4-argon",
        AiProvider.Grok => "grok-4.7",
        AiProvider.Groq => "openai/gpt-oss-120b",
        _ => "",
    };

    public static Uri GetKeysPage(AiProvider provider) => provider switch
    {
        AiProvider.Claude => new Uri("https://platform.claude.com/settings/keys"),
        AiProvider.OpenAI => new Uri("https://platform.openai.com/api-keys"),
        AiProvider.Grok => new Uri("https://console.x.ai"),
        AiProvider.Groq => new Uri("https://console.groq.com/keys"),
        _ => new Uri("https://aistudio.google.com/apikey"),
    };
}
