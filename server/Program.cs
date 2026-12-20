using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<CinemaDb>(o => o.UseSqlite("Data Source=cinema.db;Default Timeout=10"));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CinemaDb>();
    db.Database.EnsureCreated();
    if (!db.Events.Any())
    {
        var movies = new[]
        {
            new Movie { Title = "Акулий торнадо", Genre = "Ужасы", Age = 16, Duration = 87, Description = "Ураган поднимает акул из океана и обрушивает их на Лос-Анджелес. Фин пытается спасти свою семью.", Venue = "Кинотеатр КиноЛев, зал 1" },
            new Movie { Title = "Акулий торнадо 2", Genre = "Ужасы", Age = 16, Duration = 90, Description = "На Нью-Йорк надвигается новый торнадо с акулами. Фин снова вступает в борьбу со стихией.", Venue = "Кинотеатр КиноЛев, зал 2" },
            new Movie { Title = "Акулий торнадо 3", Genre = "Ужасы", Age = 16, Duration = 88, Description = "Акульи торнадо захватывают восточное побережье США, угрожая Вашингтону и Флориде.", Venue = "Кинотеатр КиноЛев, зал 1" },
            new Movie { Title = "Акулий торнадо 4: Пробуждение", Genre = "Фантастика", Age = 16, Duration = 90, Description = "После нескольких спокойных лет акульи торнадо возвращаются и обрушиваются на Лас-Вегас.", Venue = "Кинотеатр КиноЛев, зал 2" },
            new Movie { Title = "Акулий торнадо 5: Глобальное роение", Genre = "Фантастика", Age = 16, Duration = 89, Description = "Акульи торнадо распространяются по всему миру. Фин и Эйприл пытаются спасти своего сына.", Venue = "Кинотеатр КиноЛев, зал 1" },
            new Movie { Title = "Последний акулий торнадо: Как раз вовремя", Genre = "Фантастика", Age = 16, Duration = 86, Description = "Фин отправляется в прошлое, чтобы остановить первый акулий торнадо и изменить судьбу семьи.", Venue = "Кинотеатр КиноЛев, зал 2" }
        };
        foreach (var m in movies)
        {
            m.Sessions.Add(new Screening { StartsAt = DateTime.Today.AddDays(1).AddHours(12), Price = 350, Rows = 8, Columns = 10 });
            m.Sessions.Add(new Screening { StartsAt = DateTime.Today.AddDays(2).AddHours(18), Price = 450, Rows = 8, Columns = 10 });
        }
        db.Events.AddRange(movies);
        db.SaveChanges();
    }
}
app.MapGet("/api/events", async (CinemaDb db, string? genre, int? age, DateTime? date) =>
{
    var q = db.Events.Include(m => m.Sessions).AsQueryable();
    if (!string.IsNullOrWhiteSpace(genre)) q = q.Where(m => m.Genre == genre);
    if (age.HasValue) q = q.Where(m => m.Age == age);
    if (date.HasValue) q = q.Where(m => m.Sessions.Any(s => s.StartsAt.Date == date.Value.Date));
    return await q.OrderBy(m => m.Id).ToListAsync();
});
app.MapGet("/api/events/{id:int}", async (int id, CinemaDb db) =>
    await db.Events.Include(m => m.Sessions).FirstOrDefaultAsync(m => m.Id == id) is Movie m ? Results.Ok(m) : Results.NotFound());
app.MapGet("/api/sessions/{id:int}/seats", async (int id, CinemaDb db) =>
{
    var s = await db.Sessions.FindAsync(id);
    if (s == null) return Results.NotFound();
    var occupied = await db.Seats.Where(x => x.ScreeningId == id).Select(x => x.Number).ToListAsync();
    return Results.Ok(new { s.Rows, s.Columns, s.Price, occupied });
});
app.MapPost("/api/bookings", async (BookingInput i, CinemaDb db) =>
{
    if (string.IsNullOrWhiteSpace(i.Name) || i.Name.Length > 100 ||
        string.IsNullOrWhiteSpace(i.Email) || !new EmailAddressAttribute().IsValid(i.Email) || i.Email.Length > 200 ||
        string.IsNullOrWhiteSpace(i.Phone) || !System.Text.RegularExpressions.Regex.IsMatch(i.Phone, @"^\+?[0-9 ()-]{7,25}$") ||
        i.Seats == null || i.Seats.Length is < 1 or > 5 || i.Seats.Distinct().Count() != i.Seats.Length)
        return Results.BadRequest(new { message = "Проверьте контакты и выбор мест (от 1 до 5)." });
    var s = await db.Sessions.FindAsync(i.ScreeningId);
    if (s == null) return Results.NotFound();
    if (s.StartsAt <= DateTime.Now || i.Seats.Any(n => n < 1 || n > s.Rows * s.Columns))
        return Results.BadRequest(new { message = "Сеанс завершён или место не существует." });
    var b = new Booking {
        ScreeningId = s.Id, Name = i.Name.Trim(), Email = i.Email.Trim(), Phone = i.Phone.Trim(),
        Code = Guid.NewGuid().ToString("N").ToUpper(), CreatedAt = DateTime.UtcNow, Total = s.Price * i.Seats.Length,
        Seats = i.Seats.Select(n => new BookedSeat { ScreeningId = s.Id, Number = n }).ToList()
    };
    db.Bookings.Add(b);
    try { await db.SaveChangesAsync(); }
    catch (DbUpdateException) { return Results.Conflict(new { message = "Место уже занято. Выберите другое." }); }
    return Results.Json(new { b.Code, b.CreatedAt, b.Total, seats = i.Seats }, statusCode: 201);
});
app.MapPost("/api/admin/login", async (LoginInput i, HttpContext ctx, IConfiguration config) =>
{
    if (i.Username != config["Admin:Username"] || string.IsNullOrEmpty(i.Password)) return Results.Unauthorized();
    var salt = Convert.FromBase64String(config["Admin:Salt"]!);
    var expected = Convert.FromBase64String(config["Admin:PasswordHash"]!);
    var actual = Rfc2898DeriveBytes.Pbkdf2(i.Password, salt, 210000, HashAlgorithmName.SHA256, 32);
    if (!CryptographicOperations.FixedTimeEquals(actual, expected)) return Results.Unauthorized();
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, i.Username) }, CookieAuthenticationDefaults.AuthenticationScheme)));
    return Results.Ok();
});
app.MapPost("/api/admin/logout", async (HttpContext ctx) => { await ctx.SignOutAsync(); return Results.Ok(); });
var admin = app.MapGroup("/api/admin").RequireAuthorization();
admin.MapGet("/me", () => Results.Ok());
admin.MapPost("/events", async (MovieInput i, CinemaDb db) =>
{
    if (!ValidMovie(i)) return Results.BadRequest(new { message = "Заполните все поля мероприятия." });
    var m = new Movie(); Fill(m, i); db.Events.Add(m); await db.SaveChangesAsync();
    return Results.Created($"/api/events/{m.Id}", m);
});
admin.MapPut("/events/{id:int}", async (int id, MovieInput i, CinemaDb db) =>
{
    var m = await db.Events.FindAsync(id);
    if (m == null) return Results.NotFound();
    if (!ValidMovie(i)) return Results.BadRequest(new { message = "Заполните все поля мероприятия." });
    Fill(m, i); await db.SaveChangesAsync(); return Results.Ok(m);
});
admin.MapDelete("/events/{id:int}", async (int id, CinemaDb db) =>
{
    var m = await db.Events.FindAsync(id); if (m == null) return Results.NotFound();
    db.Events.Remove(m); await db.SaveChangesAsync(); return Results.NoContent();
});
admin.MapPost("/events/{id:int}/sessions", async (int id, SessionInput i, CinemaDb db) =>
{
    if (!await db.Events.AnyAsync(m => m.Id == id)) return Results.NotFound();
    if (!ValidSession(i)) return Results.BadRequest(new { message = "Проверьте дату, цену и размеры зала." });
    var s = new Screening { MovieId = id }; FillSession(s, i); db.Sessions.Add(s); await db.SaveChangesAsync();
    return Results.Created($"/api/sessions/{s.Id}/seats", s);
});
admin.MapPut("/sessions/{id:int}", async (int id, SessionInput i, CinemaDb db) =>
{
    var s = await db.Sessions.FindAsync(id); if (s == null) return Results.NotFound();
    if (!ValidSession(i)) return Results.BadRequest(new { message = "Проверьте дату, цену и размеры зала." });
    if ((s.Rows != i.Rows || s.Columns != i.Columns) && await db.Bookings.AnyAsync(b => b.ScreeningId == id))
        return Results.Conflict(new { message = "Нельзя менять схему зала при наличии бронирований." });
    FillSession(s, i); await db.SaveChangesAsync(); return Results.Ok(s);
});
admin.MapDelete("/sessions/{id:int}", async (int id, CinemaDb db) =>
{
    var s = await db.Sessions.FindAsync(id); if (s == null) return Results.NotFound();
    db.Sessions.Remove(s); await db.SaveChangesAsync(); return Results.NoContent();
});
admin.MapGet("/bookings", async (CinemaDb db, int? movieId, int? sessionId, DateTime? date) =>
{
    var q = db.Bookings.Include(b => b.Seats).Include(b => b.Screening).ThenInclude(s => s.Movie).AsQueryable();
    if (movieId.HasValue) q = q.Where(b => b.Screening.MovieId == movieId);
    if (sessionId.HasValue) q = q.Where(b => b.ScreeningId == sessionId);
    if (date.HasValue) q = q.Where(b => b.Screening.StartsAt.Date == date.Value.Date);
    return await q.OrderByDescending(b => b.CreatedAt).Select(b => new {
        b.Id, b.Code, b.Name, b.Email, b.Phone, b.CreatedAt, b.Total, b.ScreeningId,
        movie = b.Screening.Movie.Title, startsAt = b.Screening.StartsAt, columns = b.Screening.Columns,
        seats = b.Seats.Select(s => s.Number).ToArray()
    }).ToListAsync();
});
admin.MapDelete("/bookings/{id:int}", async (int id, CinemaDb db) =>
{
    var b = await db.Bookings.FindAsync(id); if (b == null) return Results.NotFound();
    db.Bookings.Remove(b); await db.SaveChangesAsync(); return Results.NoContent();
});
app.MapFallbackToFile("index.html");
app.Run();

static bool ValidMovie(MovieInput i) => !string.IsNullOrWhiteSpace(i.Title) && i.Title.Length <= 150
    && !string.IsNullOrWhiteSpace(i.Description) && i.Description.Length <= 3000
    && !string.IsNullOrWhiteSpace(i.Genre) && !string.IsNullOrWhiteSpace(i.Venue)
    && i.Duration is > 0 and <= 600 && i.Age is 0 or 6 or 12 or 16 or 18;
static void Fill(Movie m, MovieInput i)
{
    m.Title = i.Title.Trim(); m.Description = i.Description.Trim(); m.Genre = i.Genre.Trim(); m.Venue = i.Venue.Trim();
    m.Duration = i.Duration; m.Age = i.Age;
}
static bool ValidSession(SessionInput i) => i.StartsAt > DateTime.Now && i.Price is > 0 and <= 100000
    && i.Rows is > 0 and <= 20 && i.Columns is > 0 and <= 20 && i.Rows * i.Columns <= 200;
static void FillSession(Screening s, SessionInput i)
{
    s.StartsAt = i.StartsAt; s.Price = i.Price; s.Rows = i.Rows; s.Columns = i.Columns;
}
record MovieInput(string Title, string Description, string Genre, string Venue, int Age, int Duration);
record SessionInput(DateTime StartsAt, int Price, int Rows, int Columns);
record BookingInput(int ScreeningId, string Name, string Email, string Phone, int[] Seats);
record LoginInput(string Username, string Password);
