public class Hiker
{
    public int Id { get; set; }
    public long TelegramChatId { get; set; }
    public string? Name { get; set; }
    public double WeightKg { get; set; }
    public double HeightCm { get; set; }
    public int Age { get; set; }
    public string? Gender { get; set; }

    
    public string? CurrentState { get; set; }

    public double CalculateBMR()
    {
        double bmrBase = (10 * WeightKg) + (6.25 * HeightCm) - (5 * Age);
        if (Gender == "Male") return bmrBase + 5;
        else if (Gender == "Female") return bmrBase - 161;
        else return bmrBase;
    }
}