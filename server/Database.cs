using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

public class CinemaDb(DbContextOptions<CinemaDb> options) : DbContext(options)
{
    public DbSet<Movie> Events => Set<Movie>();
    public DbSet<Screening> Sessions => Set<Screening>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookedSeat> Seats => Set<BookedSeat>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<BookedSeat>().HasIndex(s => new { s.ScreeningId, s.Number }).IsUnique();
        builder.Entity<Booking>().HasIndex(b => b.Code).IsUnique();
    }
}
public class Movie
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Venue { get; set; } = "";
    public int Age { get; set; }
    public int Duration { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? Poster => Title switch
    {
        "Акулий торнадо" => "/posters/sharknado-1.jpg",
        "Акулий торнадо 2" => "/posters/sharknado-2.jpg",
        "Акулий торнадо 3" => "/posters/sharknado-3.png",
        "Акулий торнадо 4: Пробуждение" => "/posters/sharknado-4.png",
        "Акулий торнадо 5: Глобальное роение" => "/posters/sharknado-5.jpg",
        "Последний акулий торнадо: Как раз вовремя" => "/posters/sharknado-6.png",
        _ => null
    };
    public List<Screening> Sessions { get; set; } = [];
}
public class Screening
{
    public int Id { get; set; }
    public int MovieId { get; set; }
    [JsonIgnore] public Movie Movie { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public int Price { get; set; }
    public int Rows { get; set; }
    public int Columns { get; set; }
}
public class Booking
{
    public int Id { get; set; }
    public int ScreeningId { get; set; }
    public Screening Screening { get; set; } = null!;
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int Total { get; set; }
    public List<BookedSeat> Seats { get; set; } = [];
}
public class BookedSeat
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int ScreeningId { get; set; }
    public int Number { get; set; }
}
