namespace MatchATician.Models
{
    /// <summary>Display helpers shared by the admin views (mirrors the prototype's label maps).</summary>
    public static class AdminDisplay
    {
        public const string NotReviewed = "NotYetReviewed";
        public const string NoCaseFound = "ReviewedNoCaseFound";
        public const string Dismissed = "DismissedOrAcquitted";

        public static string NormalizeIntegrity(string? status) => status switch
        {
            NoCaseFound => NoCaseFound,
            Dismissed => Dismissed,
            _ => NotReviewed
        };

        public static string IntegrityLabel(string? status) => NormalizeIntegrity(status) switch
        {
            NoCaseFound => "No recorded cases in verified sources",
            Dismissed => "Dismissed or acquitted in official records",
            _ => "Not yet reviewed"
        };

        public static string IntegrityShort(string? status) => NormalizeIntegrity(status) switch
        {
            NoCaseFound => "No cases found",
            Dismissed => "Dismissed",
            _ => "Not reviewed"
        };

        public static string IntegrityBadge(string? status) => NormalizeIntegrity(status) switch
        {
            NoCaseFound => "badge-success",
            Dismissed => "badge-warning",
            _ => "badge-neutral"
        };

        public static string PositionLabel(Position position) => position switch
        {
            Position.VicePresident => "Vice President",
            _ => position.ToString()
        };

        /// <summary>First letters of the first two words, e.g. "Ana Dela Cruz" -> "AD".</summary>
        public static string Initials(string? name)
        {
            var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var letters = parts.Take(2).Select(p => char.ToUpperInvariant(p[0]));
            var result = new string(letters.ToArray());
            return result.Length == 0 ? "?" : result;
        }
    }

    public class AdminCandidateListViewModel
    {
        public List<Candidate> Rows { get; set; } = new();
        public string? Q { get; set; }
        public string? Pos { get; set; }
        public int Page { get; set; } = 1;
        public int PerPage { get; set; } = 10;
        public int Total { get; set; }
        public int TotalPages { get; set; } = 1;
        public int FirstShown => Total == 0 ? 0 : (Page - 1) * PerPage + 1;
        public int LastShown => Math.Min(Total, Page * PerPage);
    }
}