namespace WSCBS_Assignment1.Models
{
    public class MappingIdentity
    {
        public int Id { get; set; }          // EF Core needs a PK
        public string ShortCode { get; set; } = string.Empty;  // the dictionary key
        public string Url { get; set; } = string.Empty;
        public int UserId { get; set; }
    }
}
