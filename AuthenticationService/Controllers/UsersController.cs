using AuthenticationService.Services;
using Microsoft.AspNetCore.Mvc;
using AuthenticationService.Models;

[ApiController]
[Route("users")]
public class UsersController : ControllerBase
{
    private readonly AuthService _authService;

    public UsersController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpPost]
    public IActionResult Register([FromBody] User user)
    {
        if (!_authService.Register(user.Username, user.Password))
            return Conflict("User already exists");

        return Ok("User registered");
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] User user)
    {
        var token = _authService.Login(user.Username, user.Password);

        if (token == null)
            return StatusCode(403, "Forbidden");

        return Ok(new { token });
    }

    [HttpPut]
    public IActionResult UpdatePassword([FromBody] PasswordUpdateRequest request)
    {
        var success = _authService.UpdatePassword(request.Username, request.OldPassword, request.NewPassword);
        if (!success)
            return StatusCode(403, "forbidden");     // old password wrong or user not found
        if (request.OldPassword == request.NewPassword)    //bonus: if the old password matches the new one
            return Ok("You have provided the same old password");    
         
         return Ok("Password updated successfully"); // 200 OK

    }
}
