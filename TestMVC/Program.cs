using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.ResponseCompression;
using System;
using System.IO.Compression;
using TestMVC.Interface;
using TestMVC.Repository;
using TestMVC.Service;

namespace TestMVC
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Ensure ContentRootPath resolves to the project folder containing Views and wwwroot,
            // regardless of whether launched via Visual Studio, IIS Express, Solution root, or dotnet CLI.
            var contentRoot = Directory.GetCurrentDirectory();
            if (!Directory.Exists(Path.Combine(contentRoot, "Views")))
            {
                var subFolder = Path.Combine(contentRoot, "TestMVC");
                if (Directory.Exists(Path.Combine(subFolder, "Views")))
                {
                    contentRoot = subFolder;
                }
                else
                {
                    var baseDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
                    if (Directory.Exists(Path.Combine(baseDir, "Views")))
                    {
                        contentRoot = baseDir;
                    }
                }
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = args,
                ContentRootPath = contentRoot
            });

            // Add services to the container.
            builder.Services.AddControllersWithViews();
            builder.Services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();
            });
            builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
            builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

            // Cookie Authentication
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = "TestMVC.Auth";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.IsEssential = true;
                    options.LoginPath = "/Account/Login";
                    options.LogoutPath = "/Account/Logout";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.ExpireTimeSpan = TimeSpan.FromDays(7);
                    options.SlidingExpiration = true;
                    options.Events = new CookieAuthenticationEvents
                    {
                        OnValidatePrincipal = async context =>
                        {
                            // Invalidate auth cookies left over from a previous run/process so Login is always required on restart.
                            var cookieBootId = context.Principal?.FindFirst("BootId")?.Value;
                            if (!string.Equals(cookieBootId, Utility.Helper.ServerBootId, StringComparison.Ordinal))
                            {
                                context.RejectPrincipal();
                                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                            }
                        }
                    };
                });

            builder.Services.AddAuthorization();

            // Register Repositories
            builder.Services.AddScoped<IProductRepository, ProductRepository>();
            builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
            builder.Services.AddScoped<IBrandRepository, BrandRepository>();
            builder.Services.AddScoped<IAuthRepository, AuthRepository>();
            builder.Services.AddScoped<IDeviceUnitRepository, DeviceUnitRepository>();
            builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
            builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
            builder.Services.AddScoped<IPurchaseRepository, PurchaseRepository>();
            builder.Services.AddScoped<ISalesRepository, SalesRepository>();
            builder.Services.AddScoped<IExpenseRepository, ExpenseRepository>();
            builder.Services.AddScoped<IRepairRepository, RepairRepository>();
            builder.Services.AddScoped<ISalesReturnRepository, SalesReturnRepository>();
            builder.Services.AddScoped<IReportRepository, ReportRepository>();

            // Register Services
            builder.Services.AddScoped<IProductService, ProductService>();
            builder.Services.AddScoped<IBrandService, BrandService>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IDeviceUnitService, DeviceUnitService>();
            builder.Services.AddScoped<ISupplierService, SupplierService>();
            builder.Services.AddScoped<ICustomerService, CustomerService>();
            builder.Services.AddScoped<IPurchaseService, PurchaseService>();
            builder.Services.AddScoped<ISalesService, SalesService>();
            builder.Services.AddScoped<IExpenseService, ExpenseService>();
            builder.Services.AddScoped<IRepairService, RepairService>();
            builder.Services.AddScoped<ISalesReturnService, SalesReturnService>();
            builder.Services.AddScoped<IReportService, ReportService>();
            builder.Services.AddScoped<IEmailSender, Utility.EmailSender>();

            // Resolve a working local SQL Server instance if the configured server is unreachable
            var configuredConn = builder.Configuration.GetConnectionString("DefaultConnection");
            var resolvedConn = Utility.DbInitializer.ResolveConnectionString(configuredConn);
            if (!string.IsNullOrEmpty(resolvedConn) && !string.Equals(resolvedConn, configuredConn, StringComparison.Ordinal))
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = resolvedConn
                });
            }

            var app = builder.Build();

            // Ensure database schema and multi-tenant columns exist
            var connectionString = app.Configuration.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrEmpty(connectionString))
            {
                Utility.DbInitializer.EnsureDatabaseSetup(connectionString);
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
                app.UseHttpsRedirection();
            }

            app.UseResponseCompression();
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseMiddleware<Utility.ApiObservabilityMiddleware>();

            app.MapStaticAssets();

            // Map API Controllers (Attribute Routing e.g., /api/Auth/login, /api/Product/toggle-status)
            app.MapControllers();

            // Map MVC Default Route - "/" resolves to Home/Index (Dashboard; [Authorize] redirects unauthenticated users to /Account/Login)
            // and /{Controller} cleanly resolves to /{Controller}/Index
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }
}
