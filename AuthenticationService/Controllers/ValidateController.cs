using AuthenticationService.Models;
using AuthenticationService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuthenticationService.Controllers;

[ApiController]
[Route("validate")]
public class ValidateController(AuthService authService) : ControllerBase
{
    [HttpPost]
    public ActionResult<TokenValidationResult> ValidateToken(
    [FromHeader(Name = "Authorization")] string authorization)
    {
        if (string.IsNullOrWhiteSpace(authorization))
        {
            return BadRequest(new TokenValidationResult { IsValid = false });
        }

        var jwt = authorization.Trim();

        if (string.IsNullOrWhiteSpace(jwt))
        {
            return BadRequest(new TokenValidationResult { IsValid = false });
        }

        var result = authService.ValidateToken(jwt);

        if (!result.IsValid)
            return Unauthorized(result);

        return Ok(result);
    }
}
