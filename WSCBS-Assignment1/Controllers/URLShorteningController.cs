using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using WSCBS_Assignment1.Data;
using WSCBS_Assignment1.Models;

namespace WSCBS_Assignment1.Controllers;

[ApiController]
[Route("[controller]")]
public class URLShorteningController : ControllerBase
{
    private readonly AppDbContext _db;
    public URLShorteningController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UrlResponse>> GetURLWithId(string id)
    {
        var mapping = await _db.UrlMappings.FirstOrDefaultAsync(m => m.ShortCode == id);

        if (mapping is null)
            return NotFound("URL not found");

        return StatusCode(
            StatusCodes.Status301MovedPermanently,
            new UrlResponse { Value = mapping.Url }
        );
    }

    // Endpoint that returns the full URL without redirecting
    [HttpGet("expand/{id}")]
    public async Task<IActionResult> ExpandUrl(string id)
    {
        var mapping = await _db.UrlMappings.FirstOrDefaultAsync(m => m.ShortCode == id);
        if (mapping is null)
            return NotFound("URL not found");

        return Ok(new { Id = id, Url = mapping.Url });
    }

    [HttpPut("{id}")]
    [Authorize(AuthenticationSchemes = "RemoteToken")]
    public async Task<ActionResult<UrlResponse>> UpdateURLWithId(string id)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var mapping = await _db.UrlMappings.FirstOrDefaultAsync(m => m.ShortCode == id);
        if (mapping is null)
            return NotFound("URL not found");

        // only allow the user who created the URL to update it
        if (userId != mapping.UserId)
            return Forbid("You do not have permission to update this URL");

        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(raw))
            return BadRequest("Missing body");

        string? newUrl;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("url", out var urlProp))
                return BadRequest("Missing 'url'");

            newUrl = urlProp.GetString();
        }
        catch (JsonException)
        {
            return BadRequest("Invalid JSON body");
        }

        if (!IsValidURL(newUrl))
            return BadRequest("Invalid URL format");

        mapping.Url = newUrl!;
        await _db.SaveChangesAsync();

        return Ok(new UrlResponse { Value = newUrl! });
    }

    [HttpDelete("{id}")]
    [Authorize(AuthenticationSchemes = "RemoteToken")]
    public async Task<IActionResult> DeleteURLWithId(string id)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var mapping = await _db.UrlMappings.FirstOrDefaultAsync(m => m.ShortCode == id);
        if (mapping is null)
            return NotFound("URL not found"); // 404 status code

        // only allow the user who created the URL to delete it
        if (userId != mapping.UserId)
            return Forbid("You do not have permission to delete this URL");

        _db.UrlMappings.Remove(mapping);
        await _db.SaveChangesAsync(); 

        return NoContent(); // 204 status code
    }

    [HttpGet]
    [Authorize(AuthenticationSchemes = "RemoteToken")]
    public async Task<ActionResult<UrlResponses>> GetAllURLMappingKeys()
    {
        var keys = await _db.UrlMappings.Select(m => m.ShortCode).ToListAsync();

        return new UrlResponses
        {
            Value = keys.Any() ? keys.ToList() : null
        };
    }

    [HttpPost]
    [Authorize(AuthenticationSchemes = "RemoteToken")]
    public async Task <ActionResult<CreateUrlResponse>> CreateId([FromBody] CreateUrlRequest req)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (string.IsNullOrWhiteSpace(req?.Value) || !IsValidURL(req.Value))
            return BadRequest("Invalid URL format");

        var id = generateUniqueId();
        _db.UrlMappings.Add(new MappingIdentity { ShortCode = id, Url = req.Value, UserId = userId });
        await _db.SaveChangesAsync();

        return StatusCode(
            StatusCodes.Status201Created,
            new CreateUrlResponse { Id = id }
        );
    }

    [HttpDelete]
    [Authorize(AuthenticationSchemes = "RemoteToken")]
    public async Task<IActionResult> DeleteAllURLMappings()
    {
        //var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        await _db.UrlMappings.ExecuteDeleteAsync();

        var anyRemaining = await _db.UrlMappings.AnyAsync();
        return anyRemaining ? StatusCode(StatusCodes.Status500InternalServerError) : NotFound();
    }

    #region HELPER METHODS
        private static long counter = 0; //counter 

        // generate unique short ID for new URl using base62 encoding
        private string generateUniqueId()
        {
            counter++;
            return Base62Encode(counter);

        }
        
        private string Base62Encode(long value)
        {
            const string chars = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
            if (value == 0) return "0";

            string result = "";
            while (value > 0)     //repeat until the number is reduced to 0
            {
                result = chars[(int)(value % 62)] + result;
                value /= 62;
            }
            return result;
        }

        //validate a URL using a regular expression
        private bool IsValidURL(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
               return false;

           string pattern = @"^(https?):\/\/([\w\-]+\.)+[\w]{2,}(:\d+)?(\/[^\s]*)?$";
           return System.Text.RegularExpressions.Regex.IsMatch(url, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        }
    #endregion
}
