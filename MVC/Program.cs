using MVC.BAL;
using LoginReg.BAL;
using Npgsql;
using MVC.Services;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddScoped<AuthHelper>();
builder.Services.AddScoped<UserHelper>();
builder.Services.AddScoped<ProfileHelper>();
builder.Services.AddScoped<AdminHelper>();

// ── Application Services ──
builder.Services.AddScoped<RabbitMQService>();
builder.Services.AddSingleton<EmailService>();

// ── Background Workers ──
builder.Services.AddHostedService<EmailWorker>();
builder.Services.AddHostedService<NotificationConsumer>();


// Notification Service
builder.Services.AddScoped<NotificationConsumer>();

// Redis Service
builder.Services.AddSingleton<RedisService>();

builder.Services.AddScoped<NpgsqlConnection>(opt =>
{
    var conn = opt.GetRequiredService<IConfiguration>()
                  .GetConnectionString("DefaultConnection");

    return new NpgsqlConnection(conn);
});

// Session
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});


// Redis Service
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var options = new ConfigurationOptions
    {
        EndPoints = { { "redis-13757.crce281.ap-south-1-3.ec2.cloud.redislabs.com", 13757 } },
        User = "default",
        Password = "Au34YRNM6Iji6ChtDlUH5ojEcYMm0oiY",

        Ssl = false, // 🔥 MOST IMPORTANT FIX
        AbortOnConnectFail = false
    };

    return ConnectionMultiplexer.Connect(options);
});

// Redis DB
builder.Services.AddSingleton<IDatabase>(sp =>
{
    var mux = sp.GetRequiredService<IConnectionMultiplexer>();
    return mux.GetDatabase();
});


// Elasticsearch
builder.Services.AddSingleton<ElasticsearchService>();


var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// 🔥 AUTOMATIC ELASTICSEARCH SYNC ON STARTUP
_ = Task.Run(async () =>
{
    try
        {
            using (var scope = app.Services.CreateScope())
            {
                var adminHelper = scope.ServiceProvider.GetRequiredService<AdminHelper>();
                await adminHelper.SyncDatabaseToElasticsearch();
                Console.WriteLine($"✅ [Auto-Sync] Elasticsearch data is now synchronized with NeonDB at {DateTime.Now:dd-MM-yyyy HH:mm:ss}");
            }
        }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ [Auto-Sync Error] Failed to sync with Elasticsearch: {ex.Message}");
    }
});

app.Run();
