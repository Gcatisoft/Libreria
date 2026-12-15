using Amazon;
using Amazon.S3;
using AspNetCore.DataProtection.Aws.S3;
using Librerias.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Librerias
{
    public class Startup {
        public IConfiguration Configuration { get; } 
 


        private readonly IWebHostEnvironment _env;

        public Startup(IConfiguration configuration, IWebHostEnvironment env) {
            Configuration = configuration;
            _env = env;
          
        }

     
        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services) {
            // Supabase (PostgreSQL). Las columnas de fecha son "timestamp" sin zona
            // horaria y el codigo usa DateTime.Now; sin este switch Npgsql rechaza
            // los DateTime que no son UTC.
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
            // QuestPDF: licencia Community, gratuita para empresas con facturacion anual menor a USD 1M.
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            services.AddDbContext<LibreriasContext>(options => options.UseNpgsql(Configuration.GetConnectionString("db")));
            services.AddControllersWithViews().AddRazorRuntimeCompilation();
            services.AddRazorPages();

            // Si la API recibe datos con un formato inesperado, se responde en español y se
            // dice qué campo falló (en lugar de "One or more validation errors occurred").
            services.Configure<Microsoft.AspNetCore.Mvc.ApiBehaviorOptions>(o =>
            {
                o.InvalidModelStateResponseFactory = ctx =>
                {
                    var campos = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(
                        System.Linq.Enumerable.Where(ctx.ModelState, e => e.Value.Errors.Count > 0),
                        e => string.IsNullOrEmpty(e.Key) ? "datos" : e.Key.TrimStart('$', '.')));
                    var detalle = campos.Count > 0 ? " (" + string.Join(", ", System.Linq.Enumerable.Take(campos, 5)) + ")" : "";
                    return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new
                    {
                        message = "Algunos datos no tienen el formato esperado" + detalle + ". Recargá la página y probá de nuevo; si sigue pasando, avisanos."
                    });
                };
            });


            services.Configure<CookiePolicyOptions>(options => {
                // This lambda determines whether user consent for non-essential cookies is needed for a given request.
                options.CheckConsentNeeded = context => true;
                options.MinimumSameSitePolicy = SameSiteMode.None;
                
            });
            
            
            services.AddSession(options => {
                options.Cookie.Name = ".Soft.Session";
                options.IdleTimeout = TimeSpan.FromHours(2);
                options.Cookie.IsEssential = true;
            });


            // Rol administrador: el login guarda el claim "Admin" con "True"/"False"
            services.AddAuthorization(options =>
            {
                options.AddPolicy("Admin", policy => policy.RequireClaim("Admin", "True", "true"));
            });

            services.AddMvc().AddRazorPagesOptions(options =>
            {
                options.Conventions.AuthorizePage("/Index");
                options.Conventions.AuthorizeFolder("/");
                options.Conventions.AuthorizeFolder("/Articulos", "Admin");
                options.Conventions.AuthorizeFolder("/Usuarios", "Admin");
                options.Conventions.AuthorizeFolder("/Reportes", "Admin");
                options.Conventions.AllowAnonymousToPage("/Login");
                options.Conventions.AllowAnonymousToPage("/CrearUsuario");
                options.Conventions.AllowAnonymousToPage("/Error");
            });

            // Los avisos de "guardado con exito" viajan en TempData; la cookie
            // tiene que ser esencial porque la app pide consentimiento de cookies.
            services.Configure<Microsoft.AspNetCore.Mvc.CookieTempDataProviderOptions>(o => o.Cookie.IsEssential = true);


            services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options => {
                options.LoginPath = new PathString("/Login");
                options.AccessDeniedPath = new PathString("/Denied");
                options.ExpireTimeSpan = TimeSpan.FromHours(10);
                options.Cookie.SecurePolicy = CookieSecurePolicy.None;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.IsEssential = true;
            });


            services.Configure<IdentityOptions>(options => {
                // Password settings.
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireUppercase = true;
                options.Password.RequiredLength = 6;
                options.Password.RequiredUniqueChars = 1;

                // Lockout settings.
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers = true;

                // User settings.
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
                options.User.RequireUniqueEmail = false;
            });

            services.AddAntiforgery(o => o.HeaderName = "XSRF-TOKEN");

            services.Configure<RequestLocalizationOptions>(options => {
                options.DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture("en-US");
                options.SupportedCultures = new List<CultureInfo> { new CultureInfo("en-US") };
                options.RequestCultureProviders.Clear();
            });

            services.AddAWSService<IAmazonS3>();
            // Llaves que firman las cookies de login y los enlaces a las familias. En localhost van a
            // una carpeta (DATAPROTECTION_DIR o ".keys"). En Docker o Render van a la base: el disco se
            // borra cada vez que el servicio se duerme, se reinicia o se publica, y con llaves nuevas
            // se cierran todas las sesiones y dejan de andar los enlaces ya enviados. S3 solo en Lambda.
            var enLambda = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AWS_LAMBDA_FUNCTION_NAME"));
            if (!_env.IsDevelopment() && !enLambda)
            {
                services.AddDataProtection().SetApplicationName("ListaExpress").PersistKeysToDbContext<LibreriasContext>();
            }
            else if (!enLambda)
            {
                var dir = Environment.GetEnvironmentVariable("DATAPROTECTION_DIR")
                          ?? System.IO.Path.Combine(_env.ContentRootPath, ".keys");
                services.AddDataProtection().PersistKeysToFileSystem(new System.IO.DirectoryInfo(dir));
            }
            else
            {
                services.AddDataProtection().PersistKeysToAwsS3(
                     new AmazonS3Client(RegionEndpoint.SAEast1),
                     new S3XmlRepositoryConfig("multidealerfiles")
                     {
                         MaxS3QueryConcurrency = 100,
                         KeyPrefix = "DataProtectionKeys/Libreria/",
                     });
            }


             


            CultureInfo cultura = new CultureInfo("en-US");
            cultura.DateTimeFormat.FirstDayOfWeek = DayOfWeek.Monday;
            cultura.DateTimeFormat.FullDateTimePattern = "dd/MM/yyyy HH:mm";
            cultura.DateTimeFormat.LongDatePattern = "dddd, d' de 'MMMM' de 'yyyy";
            cultura.DateTimeFormat.LongTimePattern = "HH:mm:ss";
            cultura.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
            cultura.DateTimeFormat.ShortTimePattern = "HH:mm";
            CultureInfo.CurrentCulture = cultura;
                       
          
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env) {
            // Crea las tablas nuevas si faltan (por ejemplo, la de alumnos de cada lista).
            Utilidades.Esquema.Actualizar(app.ApplicationServices);

            // Detras del proxy de Render/Docker: tomar el esquema https real.
            var fwd = new ForwardedHeadersOptions { ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto };
            fwd.KnownIPNetworks.Clear();
            fwd.KnownProxies.Clear();
            app.UseForwardedHeaders(fwd);
            app.UseSession();
            if (env.IsDevelopment()) {
                app.UseDeveloperExceptionPage();
            } else {

                app.UseExceptionHandler("/Error");
                app.UseHsts();

            }

            app.UseCors(
              options => options
                  .WithOrigins("*")
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .SetPreflightMaxAge(TimeSpan.FromSeconds(2520))
              );


            app.UseCookiePolicy(new CookiePolicyOptions
            {
                MinimumSameSitePolicy = SameSiteMode.Strict,
            });

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();
            app.UseRequestLocalization();
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapRazorPages();
            });

        }
    }
}
