using AuthenticationService.Data;
using AuthenticationService.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AuthenticationService.Services;

public class AuthService
{
    private readonly ApplicationDbContext _context;

    //secret key for signing 
    private readonly string _secretKey = "my_secret_key_12345";

    public AuthService(ApplicationDbContext context)
    {
        _context = context;
    }

    public bool Register(string username, string password)
    {
        var exists = _context.Users.Any(u => u.Username.ToLower() == username.ToLower());

        if (exists)
            return false;

        var user = new User   //register new user
        {
            Username = username,
            Password = HashPassword(password)   //save hashed password
        };

        _context.Users.Add(user);
        _context.SaveChanges();
        return true;
    }

    public string? Login(string username, string password)
    {   
        var user = _context.Users.FirstOrDefault(u => u.Username == username);

        if (user == null)
             return null;

        //Hash the provided password and compare it with real password
        if (user.Password != HashPassword(password))
            return null;

        return GenerateJwt(username);
    }

    public bool UpdatePassword(string username, string oldPassword, string newPassword)
    {
        var hashedOldInput = HashPassword(oldPassword);  //Hash old password

        var user = _context.Users.FirstOrDefault(u => u.Username == username && u.Password == hashedOldInput);
        if (user == null) return false;

        var hashedNew = HashPassword(newPassword);   //hash new entered password

        user.Password = hashedNew;
        _context.SaveChanges();
        return true;
    }

     private string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }

    //manually JWT generation
    private string GenerateJwt(string username)
    {
        // Header: must be JSON and then Base64Url encoded
        var header = new
        {
            alg = "HS256",      //HMAC-SHA256 siging algorithm
            typ = "JWT"         //token type
        };

        string headerJson = JsonSerializer.Serialize(header);    //convert header to JSON string 
        string headerBase64 = Base64UrlEncode(headerJson);       //encode JSON using Base64Url

        //payload (Minimal information about the user as required)
        var payload = new
        {
            sub = username,                                               //identifier of the authentificated user
            exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()   //expiration time 1 hour
        };

        string payloadJson = JsonSerializer.Serialize(payload);   //convert payload to JSON string
        string payloadBase64 = Base64UrlEncode(payloadJson);      //Base64Url encode to payload

        //Signature (ensures the token has not been tampered with) by hashing: Base64Url(header) + . + Base64Url(payload)
        string unsignedToken = $"{headerBase64}.{payloadBase64}";
        byte[] signatureBytes = ComputeHmacSha256(unsignedToken, _secretKey);   //compute HMAC SHA256 hash using the secret key
        string signatureBase64 = Base64UrlEncode(signatureBytes);               //Base64Url encode the Signature          

        // final token
        return $"{headerBase64}.{payloadBase64}.{signatureBase64}";
    }


    private byte[] ComputeHmacSha256(string data, string key)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    //for string input
    private string Base64UrlEncode(string input)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(input))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
    
    //for byte array input (for encoding the signature bytes)
    private string Base64UrlEncode(byte[] input)
    {
        return Convert.ToBase64String(input)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static byte[] Base64UrlDecode(string input)
    {
        var s = input.Replace('-', '+').Replace('_', '/');

        // Restore padding
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
            case 0: break;
            default:
                throw new FormatException("Invalid Base64Url string length.");
        }

        return Convert.FromBase64String(s);
    }

    public string? GetUsernameFromJwt(string token)
    {
        try
        {
            // Split the token into parts: header.payload.Signature
            var parts = token.Split('.');
            if (parts.Length != 3) return null;

            var headerBase64 = parts[0];
            var payloadBase64 = parts[1];
            var signatureBase64 = parts[2];

            //Recompute signature
            var unsignedToken = $"{headerBase64}.{payloadBase64}";
            var expectedSigBytes = ComputeHmacSha256(unsignedToken, _secretKey);

            // Decode provided signature bytes from Base64Url
            var providedSigBytes = Base64UrlDecode(signatureBase64);

            // Decode payload JSON (Base64Url)
            var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(payloadBase64));

            using var doc = JsonDocument.Parse(payloadJson);  //deserialize JSON payload to access claims
            var root = doc.RootElement;

            // Check expiration
            if (!root.TryGetProperty("exp", out var expProp))
                return null;

            var exp = expProp.GetInt64();
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp)
                return null;

            // Get sub
            if (!root.TryGetProperty("sub", out var subProp))
                return null;

            return subProp.GetString(); // return username
        }
        catch
        {
            return null; // invalid token
        }
    }

    public TokenValidationResult ValidateToken(string token)
    {
        try
        {
            var username = GetUsernameFromJwt(token);
            if (username == null)
                return new TokenValidationResult { IsValid = false };

            var user = _context.Users.FirstOrDefault(u => u.Username == username);
            if (user == null)
                return new TokenValidationResult { IsValid = false };

            return new TokenValidationResult
            {
                IsValid = true,
                UserId = user.Id,
            };
        }
        catch
        {
            return new TokenValidationResult { IsValid = false };
        }
    }
}