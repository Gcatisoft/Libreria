using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace Librerias
{
    public class LocalEntryPoint
    {
        public static void Main(string[] args)
        {
            // Variables locales (conexion a Supabase) desde Librerias/.env
            Utilidades.DotEnv.Load();
            CreateHostBuilder(args).Build().Run();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                });
    }
}
