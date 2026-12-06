using FitnessApp.Data;
using FitnessApp.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = SessionConfiguration.GetIdleTimeout(builder.Configuration);
});
builder.WebHost.ConfigureKestrel(options =>
    options.Limits.MaxRequestBodySize = 110 * 1024 * 1024);
builder.Services.AddDbContext<FitnessDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("FitnessDatabase")));
builder.Services.Configure<ExerciseMediaStorageOptions>(
    builder.Configuration.GetSection(ExerciseMediaStorageOptions.SectionName));
builder.Services.AddSingleton<ExerciseMediaService>();
builder.Services.AddSingleton<WorkoutGenerator>();
builder.Services.AddScoped<UserProfileService>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FitnessDbContext>();
    await db.Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseSession();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
