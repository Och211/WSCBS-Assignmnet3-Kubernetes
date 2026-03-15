namespace AuthenticationService.Models
{
    public class TokenValidationResult
    {
        public bool IsValid { get; set; }
        public int UserId { get; set; }
    }
}
