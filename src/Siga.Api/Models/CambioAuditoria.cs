namespace Siga.Web.Models;

public class CambioAuditoria
{
    public long Id
    {
        get; set;
    }
    public int EmpresaId
    {
        get; set;
    }
    public string Entidad { get; set; } = "";
    public int RegistroId
    {
        get; set;
    }
    public string Accion { get; set; } = "";
    public string UsuarioId { get; set; } = "";
    public string Usuario { get; set; } = "";
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
    public string? AntesJson
    {
        get; set;
    }
    public string DespuesJson { get; set; } = "";
    public string Motivo { get; set; } = "";
}
