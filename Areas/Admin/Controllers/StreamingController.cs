using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace CovenantMedia.Areas.Admin.Controllers;
[Area("Admin"),Authorize]
public class StreamingController:Controller { public IActionResult Index()=>View(); }
