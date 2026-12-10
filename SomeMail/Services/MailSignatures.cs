namespace SomeMail.Services;

// Firma: un texto fijo (nombre, teléfono, correo…) que se añade al final del correo que estás escribiendo
public sealed class MailSignature
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "";

    public string Text { get; set; } = "";
}
