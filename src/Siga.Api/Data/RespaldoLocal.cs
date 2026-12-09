using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Siga.Web.Data;

// SQLite toma una copia coherente incluso si la aplicación sigue abierta.
public static class RespaldoLocal
{
    public static void Crear(string baseActual, string archivoZip)
    {
        if (!File.Exists(baseActual))
            throw new InvalidOperationException("Todavía no existe la base de SIGA.");
        if (File.Exists(archivoZip))
            throw new InvalidOperationException("Ya existe ese respaldo; elegí otro nombre.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(archivoZip))!);
        var temporal = Path.Combine(Path.GetTempPath(), "siga-respaldo-" + Guid.NewGuid() + ".db");

        try
        {
            using (var origen = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = baseActual, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
            using (var copia = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temporal, Pooling = false }.ToString()))
            {
                origen.Open();
                copia.Open();
                origen.BackupDatabase(copia);
            }
            using var zip = ZipFile.Open(archivoZip, ZipArchiveMode.Create);
            zip.CreateEntryFromFile(temporal, "siga.db", CompressionLevel.Optimal);
            var claves = Path.Combine(Path.GetDirectoryName(baseActual)!, "keys");
            if (Directory.Exists(claves))
                foreach (var f in Directory.EnumerateFiles(claves, "*.xml"))
                    zip.CreateEntryFromFile(f, "keys/" + Path.GetFileName(f));
        }
        finally { if (File.Exists(temporal)) File.Delete(temporal); }
    }

    public static int Verificar(string archivoZip)
    {
        var temporal = Path.Combine(Path.GetTempPath(), "siga-recuperacion-" + Guid.NewGuid() + ".db");

        try
        {
            using (var zip = ZipFile.OpenRead(archivoZip))
            {
                var entrada = zip.GetEntry("siga.db") ?? throw new InvalidOperationException("El respaldo no contiene siga.db.");
                entrada.ExtractToFile(temporal);
            }
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temporal, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            db.Open();
            using (var check = db.CreateCommand())
            {
                check.CommandText = "PRAGMA integrity_check";
                if ((string?)check.ExecuteScalar() != "ok")
                    throw new InvalidOperationException("El respaldo tiene errores de integridad.");
            }
            using (var existe = db.CreateCommand())
            {
                existe.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Fotografias'";
                if ((long)existe.ExecuteScalar()! == 0)
                    return 0;
            }
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT Contenido,HuellaSha256 FROM Fotografias";
            using var reader = cmd.ExecuteReader();
            var cantidad = 0;
            while (reader.Read())
            {
                if (Convert.ToHexString(SHA256.HashData((byte[])reader[0])) != reader.GetString(1))
                    throw new InvalidOperationException("Una fotografía del respaldo no coincide con su original.");
                cantidad++;
            }
            return cantidad;
        }
        finally { if (File.Exists(temporal)) File.Delete(temporal); }
    }
}
