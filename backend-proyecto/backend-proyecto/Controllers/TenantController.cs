using AutoMapper;
using backend_proyecto.Models.DTOs;
using backend_proyecto.Services;
using backend_proyecto.Utils.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace backend_proyecto.Controllers
{
    [Route("api/tenants")]
    [ApiController]
    public class TenantController : ControllerBase
    {
        private readonly TenantServices _tenantServices;
        private readonly PermissionServices _permissionServices;
        private readonly IUserServices _userServices;
        private readonly AuthServices _authServices;
        private readonly IMapper _mapper;
        private readonly TenantSubscriptionService _tenantSubscriptionService;

        public TenantController(
            TenantServices tenantServices,
            IUserServices userServices,
            AuthServices authServices,
            IMapper mapper,
            PermissionServices permissionServices,
            TenantSubscriptionService tenantSubscriptionService)
        {
            _tenantServices = tenantServices;
            _userServices = userServices;
            _authServices = authServices;
            _mapper = mapper;
            _permissionServices = permissionServices;
            _tenantSubscriptionService = tenantSubscriptionService;
        }

        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(List<ResponseTenantDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<ResponseTenantDTO>>> GetAll()
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")?.Value!);
                var tenants = await _tenantServices.GetAll(userId);
                return Ok(tenants);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpGet("{id}")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseTenantDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseTenantDTO>> GetOneById(int id)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);
                var tenant = await _tenantServices.GetById(id, userId);
                return Ok(tenant);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpGet("user/{targetUserId}")]
        [Authorize]
        [ProducesResponseType(typeof(List<ResponseMyTenantDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<ResponseMyTenantDTO>>> GetAllByOwnerId(int targetUserId)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);
                var tenants = await _tenantServices.GetAllByUserId(targetUserId, userId);
                return Ok(tenants);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpPost]
        [Authorize]
        [ProducesResponseType(typeof(ResponseTenantDTO), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseTenantDTO>> CreateOne([FromBody] CreateTenantDTO createTenantDTO)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);
                var tenant = await _tenantServices.CreateOne(createTenantDTO, userId);

                var user = await _userServices.GetOneById(createTenantDTO.OwnerUserId);
                var userDto = _mapper.Map<UserWithoutPassDTO>(user);

                var token = await _authServices.GenerateJwt(userDto);
                _authServices.SetCookie(token, HttpContext);

                return Created("Created", tenant);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.ToString());
            }
        }

        [HttpDelete("{id}")]
        [Authorize]
        [ProducesResponseType(typeof(void), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult> DeleteOneById(int id)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")?.Value!);
                await _tenantServices.DeleteOne(id, userId);
                return Ok("Tenant Successfully Deleted");
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpPatch("{id}/activate")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> ActivateOneById(int id)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);
                await _tenantServices.SetTenantActive(id, userId, true);
                return NoContent();
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpPatch("{id}/deactivate")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> DeactivateOneById(int id)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);
                await _tenantServices.SetTenantActive(id, userId, false);
                return NoContent();
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpPut("{id}")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseTenantDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseTenantDTO>> UpdateOneById(int id, [FromBody] UpdateTenantDTO dto)
        {
            try
            {
                var ownerUserId = int.Parse(User.FindFirst("id")?.Value!);
                var tenant = await _tenantServices.UpdateOne(id, ownerUserId, dto);
                return Ok(tenant);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpPut("{id}/plan")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseTenantPlanDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseTenantPlanDTO>> ChangePlan(
            int id,
            [FromBody] ChangeTenantPlanDTO dto)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);
                var plan = await _tenantSubscriptionService.ChangePlanAsync(
                    id,
                    dto.TenantPlanId,
                    userId);

                return Ok(_mapper.Map<ResponseTenantPlanDTO>(plan));
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        [HttpGet("my-tenants")]
        [Authorize]
        [ProducesResponseType(typeof(List<ResponseMyTenantDTO>), StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ResponseMyTenantDTO>>> GetMyTenants(
            [FromQuery] bool onlyOwned = false)
        {
            var userId = int.Parse(
                User.FindFirst("id")!.Value
            );

            var tenants =
                await _tenantServices.GetMyTenants(
                    userId,
                    onlyOwned: onlyOwned
                );

            return Ok(tenants);
        }

        [HttpGet("{tenantId}/my-permissions")]
        [Authorize]
        public async Task<IActionResult> GetMyPermissionsInTenant(
            int tenantId)
        {
            var userId = int.Parse(
                User.FindFirst("id")?.Value!
            );

            var result =
                await _permissionServices.GetUserPermissionsInTenant(
                    userId,
                    tenantId
                );

            return Ok(result);
        }

        [HttpGet("pending-payment")]
        public async Task<ActionResult<List<ResponseTenantDTO>>> GetPendingPaymentTenants()
        {
            var userId = int.Parse(User.FindFirst("id")?.Value!);

            var tenants = await _tenantServices.GetPendingPaymentTenants(userId);

            return Ok(tenants);
        }

        [HttpPost("request")]
        [Authorize]
        public async Task<IActionResult> RequestTenant(
            [FromForm] RequestTenantDTO dto)
        {
            try
            {
                var userId = int.Parse(
                    User.FindFirst("id")!.Value
                );

                await _tenantServices.RequestTenant(
                    userId,
                    dto
                );

                return Ok(new
                {
                    message = "Solicitud enviada correctamente."
                });
            }
            catch (HttpResponseError ex)
            {
                return StatusCode(
                    (int)ex.StatusCode,
                    ex.Message
                );
            }
            catch (Exception ex)
            {
                return StatusCode(
                    (int)HttpStatusCode.InternalServerError,
                    ex.Message
                );
            }
        }

        [HttpGet("create-from-token")]
        [Authorize]
        public async Task<IActionResult> GetTenantDataFromToken(
            [FromQuery] string token)
        {
            try
            {
                var userId = int.Parse(
                    User.FindFirst("id")!.Value
                );

                var data =
                    await _tenantServices.GetTenantDataFromToken(
                        userId,
                        token
                    );

                return Ok(data);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode(
                    (int)ex.StatusCode,
                    ex.Message
                );
            }
        }

        [HttpPost("create-from-token")]
        [Authorize]
        public async Task<IActionResult> CreateTenantFromToken(
            [FromBody] CreateTenantFromTokenDTO dto)
        {
            try
            {
                var userId = int.Parse(
                    User.FindFirst("id")!.Value
                );

                var result =
                    await _tenantServices.CreateTenantFromToken(
                        userId,
                        dto
                    );

                return Ok(result);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode(
                    (int)ex.StatusCode,
                    ex.Message
                );
            }
        }

        [HttpPost("{tenantId}/send-email-creation")]
        [Authorize]
        public async Task<IActionResult> SendTenantCreatedEmail(int tenantId)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")!.Value);

                await _tenantServices.SendTenantCreatedEmailToOwner(
                    userId,
                    tenantId
                );

                return Ok(new { message = "Correo enviado correctamente." });
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
        }

        [HttpGet("onboarding")]
        [Authorize]
        public async Task<IActionResult> GetOnboarding()
        {
            var userIdClaim = User.FindFirst("id")?.Value;

            if (!int.TryParse(userIdClaim, out var userId))
                return Unauthorized();

            try
            {
                var result = await _tenantServices.GetOnboarding(userId);

                return Ok(result);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
        }

        [HttpPut("onboarding/current-step")]
        [Authorize]
        public async Task<IActionResult> UpdateOnboardingCurrentStep(
            [FromBody] UpdateOnboardingStepDTO dto)
        {
            var userIdClaim = User.FindFirst("id")?.Value;

            if (!int.TryParse(userIdClaim, out var userId))
                return Unauthorized();

            try
            {
                await _tenantServices.UpdateOnboardingCurrentStep(
                    userId,
                    dto.CurrentStep
                );

                return NoContent();
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
        }

        [HttpPut("onboarding/complete-step")]
        [Authorize]
        public async Task<IActionResult> CompleteOnboardingStep(
            [FromBody] CompleteOnboardingStepDTO dto)
        {
            var userIdClaim = User.FindFirst("id")?.Value;

            if (!int.TryParse(userIdClaim, out var userId))
                return Unauthorized();

            try
            {
                await _tenantServices.CompleteOnboardingStep(
                    userId,
                    dto.Step
                );

                return NoContent();
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, ex.Message);
            }
        }
    }
}
