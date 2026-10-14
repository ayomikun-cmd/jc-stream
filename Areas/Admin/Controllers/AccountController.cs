using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using System.Collections.Concurrent;
namespace CovenantMedia.Areas.Admin.Controllers;
[Area("Admin"), Authorize]
public class AccountController(IConfiguration config, IMemoryCache attempts) : Controller
{
 private static readonly ConcurrentDictionary<string, object> AttemptLocks = new();
 [AllowAnonymous, HttpGet] public IActionResult Login() => View(new LoginInput());
 [AllowAnonymous, HttpPost, EnableRateLimiting("login")]
 public async Task<IActionResult> Login(LoginInput input)
 {
  var expected=config["Admin:Password"];
  if(!ModelState.IsValid) return View(input);
  var attemptKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{HttpContext.Connection.RemoteIpAddress}:{input.Username}")));
  if (attempts.TryGetValue<DateTime>("lock:" + attemptKey, out var until) && until > DateTime.UtcNow)
  { ModelState.AddModelError("", "Too many failed sign-in attempts. Try again in 15 minutes."); return View(input); }
  if(string.IsNullOrEmpty(expected) || input.Username != config["Admin:Username"] ||
   !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(input.Password)), SHA256.HashData(Encoding.UTF8.GetBytes(expected))))
  {
   var gate = AttemptLocks.GetOrAdd(attemptKey, _ => new object());
   lock (gate)
   {
    attempts.TryGetValue<int>("count:" + attemptKey, out var count);
    count++;
    attempts.Set("count:" + attemptKey, count, TimeSpan.FromMinutes(15));
    if (count >= 5) { attempts.Set("lock:" + attemptKey, DateTime.UtcNow.AddMinutes(15), TimeSpan.FromMinutes(15)); attempts.Remove("count:" + attemptKey); AttemptLocks.TryRemove(attemptKey, out _); }
   }
   ModelState.AddModelError("", "Unable to sign in. Check your credentials or wait 15 minutes if you have made several attempts."); return View(input);
  }
  attempts.Remove("count:" + attemptKey); attempts.Remove("lock:" + attemptKey); AttemptLocks.TryRemove(attemptKey, out _);
  await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.Name,input.Username)},CookieAuthenticationDefaults.AuthenticationScheme)));
  return RedirectToAction("Index","Services");
 }
 [Authorize,HttpPost] public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); return RedirectToAction("Index","Home",new { area="" }); }
}
public class LoginInput
{
 [Required] public string Username {get;set;}="";
 [Required,DataType(DataType.Password)] public string Password {get;set;}="";
}

