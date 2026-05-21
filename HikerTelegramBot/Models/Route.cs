namespace HikerTelegramBot.Models
{
    public class Route
    {
        public int Id { get; set; }
        public int HikerId { get; set; }
        public Hiker? Hiker { get; set; }

        public string? Destination { get; set; } 
        public int Days { get; set; } 
        public string? DifficultyLevel { get; set; } 
        
        public double CalculateTotalDailyCalories(double bmr)
        {
            
            return DifficultyLevel switch
            {
                "Easy" => bmr * 1.3,   
                "Medium" => bmr * 1.5, 
                "Hard" => bmr * 1.8,   
                _ => bmr * 1.4         
            };
        }
    }
}