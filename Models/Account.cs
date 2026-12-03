using System.Text.Json.Serialization;

namespace SomeMail.Models;

public sealed class Account
{
    public string Id { get; set; } = NewId();

    public string Name { get; set; } = "";

    public MailProvider Provider { get; set; }

    public bool NotificationsMuted { get; set; }

    public double ZoomFactor { get; set; } = 1.0;

    // Debe cumplir las reglas de nombre de perfil de WebView2 (ASCII, máx. 64 caracteres)
    [JsonIgnore]
    public string ProfileName => "acc" + Id;

    public static string NewId() => Guid.NewGuid().ToString("N");
}
