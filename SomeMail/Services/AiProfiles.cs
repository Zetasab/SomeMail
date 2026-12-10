namespace SomeMail.Services;

// Perfil de estilo que se manda a la IA junto con la petición (tono, trato, para quién suele ser)
public sealed class AiProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "";

    public string Instructions { get; set; } = "";
}

public static class AiProfiles
{
    // El predeterminado no se guarda: siempre existe, va el primero y no lleva instrucciones extra
    public const string DefaultId = "default";

    public static AiProfile Default => new() { Id = DefaultId, Name = Loc.Get("Profiles.Default") };

    public static IReadOnlyList<AiProfile> All(AppSettings settings) =>
        [Default, .. settings.AiProfiles ?? []];

    public static AiProfile Find(AppSettings settings, string? id) =>
        settings.AiProfiles?.FirstOrDefault(p => p.Id == id) ?? Default;

    // Primera vez: dos perfiles de ejemplo que se pueden editar o borrar
    public static bool EnsureExamples(AppSettings settings)
    {
        if (settings.AiProfiles is not null)
        {
            return false;
        }

        settings.AiProfiles =
        [
            new AiProfile { Name = Loc.Get("Profiles.ProfessionalName"), Instructions = Loc.Get("Profiles.ProfessionalText") },
            new AiProfile { Name = Loc.Get("Profiles.FriendlyName"), Instructions = Loc.Get("Profiles.FriendlyText") },
        ];
        return true;
    }
}
