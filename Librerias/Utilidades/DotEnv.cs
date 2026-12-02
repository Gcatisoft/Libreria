using System;
using System.IO;

namespace Librerias.Utilidades
{
    /// <summary>
    /// Carga un archivo .env (CLAVE=valor por linea) como variables de entorno.
    /// ASP.NET lee "ConnectionStrings__db" como ConnectionStrings:db.
    /// No pisa variables que ya existan (por ejemplo las de Lambda).
    /// </summary>
    public static class DotEnv
    {
        public static void Load(string path = ".env")
        {
            if (!File.Exists(path)) return;

            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                var key = line[..eq].Trim();
                var value = line[(eq + 1)..].Trim();
                if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
                    value = value[1..^1];

                if (Environment.GetEnvironmentVariable(key) == null)
                    Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
