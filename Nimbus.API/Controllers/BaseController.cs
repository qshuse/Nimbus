using Nimbus.Infrastructure.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Nimbus.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public abstract class BaseController : ControllerBase
{
    protected readonly IServiceManager _serviceManager;

    protected BaseController(IServiceManager serviceManager) => _serviceManager = serviceManager;
}
