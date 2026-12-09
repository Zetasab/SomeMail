using System.Text.Json;
using System.Text.Json.Serialization;
using SomeMail.Models;

namespace SomeMail.Services;

public sealed class AccountStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public List<Account> Load()
    {
        if (!File.Exists(AppPaths.AccountsFile))
        {
            return [];
        }

        try
        {
            var json = File.ReadAllText(AppPaths.AccountsFile);
            var data = JsonSerializer.Deserialize<AccountsDocument>(json, JsonOptions);
            var accounts = data?.Accounts ?? [];
            foreach (var account in accounts)
            {
                // Un id editado a mano rompería el nombre de perfil de WebView2
                if (!Guid.TryParseExact(account.Id, "N", out _))
                {
                    account.Id = Account.NewId();
                }

                account.ZoomFactor = Math.Clamp(account.ZoomFactor, 0.25, 5.0);
            }

            return accounts;
        }
        catch (JsonException ex)
        {
            Log.Error("Load accounts", ex);
            // Se aparta el archivo dañado para no sobrescribirlo con una lista vacía al guardar
            File.Move(AppPaths.AccountsFile, AppPaths.AccountsFile + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}");
            return [];
        }
    }

    public void Save(IEnumerable<Account> accounts)
    {
        Directory.CreateDirectory(AppPaths.Root);
        var data = new AccountsDocument { Accounts = accounts.ToList() };
        var tempFile = AppPaths.AccountsFile + ".tmp";
        File.WriteAllText(tempFile, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(tempFile, AppPaths.AccountsFile, overwrite: true);
    }

    private sealed class AccountsDocument
    {
        public int Version { get; set; } = 1;

        public List<Account> Accounts { get; set; } = [];
    }
}
