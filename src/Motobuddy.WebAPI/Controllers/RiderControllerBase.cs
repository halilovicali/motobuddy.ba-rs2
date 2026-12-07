using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Motobuddy.WebAPI.Controllers;

[ApiController]
[Authorize]
public abstract class RiderControllerBase : ControllerBase
{
    protected int RiderId => int.Parse(User.FindFirst("sub")!.Value, CultureInfo.InvariantCulture);
}
