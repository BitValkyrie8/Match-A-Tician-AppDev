namespace MatchATician.Models
{
    public static class PromiseDisplay
    {
        public static string Label(PromiseStatus status) => status switch
        {
            PromiseStatus.InProgress => "In Progress",
            PromiseStatus.Fulfilled => "Fulfilled",
            _ => "Pending"
        };
    }
}