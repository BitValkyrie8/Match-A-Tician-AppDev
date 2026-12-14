using System.ComponentModel.DataAnnotations;

namespace MatchATician.Models
{
    public class ContactRequestViewModel
    {
        public string? Name { get; set; }

        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Please select a category.")]
        public string Category { get; set; } = "General Inquiry";

        [Required(ErrorMessage = "Please provide a candidate or page reference.")]
        public string Reference { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your message.")]
        public string Message { get; set; } = string.Empty;

        [Url(ErrorMessage = "Please enter a valid URL starting with http:// or https://.")]
        public string? SourceUrl { get; set; }
    }
}