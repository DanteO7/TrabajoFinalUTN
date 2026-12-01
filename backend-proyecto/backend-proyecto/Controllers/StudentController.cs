using backend_proyecto.Enums;
using backend_proyecto.Models.DTOs;
using backend_proyecto.Services;
using backend_proyecto.Utils.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace backend_proyecto.Controllers
{
    [Route("api/students")]
    [ApiController]
    public class StudentController : ControllerBase
    {
        private readonly StudentServices _studentServices;
        public StudentController(StudentServices studentServices)
        {
            _studentServices = studentServices;
        }

        [HttpPost("assign")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseStudentDTO), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseStudentDTO>> AssignOne([FromBody] AssignStudentDTO assignStudentDTO)
        {
            try
            {
                var student = await _studentServices.AssignOne(assignStudentDTO);
                return Created("Assigned", student);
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
        [ProducesResponseType(typeof(ResponseStudentDTO), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseStudentDTO>> CreateWithoutUser([FromBody] CreateStudentDTO createStudentDTO)
        {
            try
            {
                var student = await _studentServices.CreateWithoutUser(createStudentDTO);
                return Created("Created", student);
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

        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(List<ResponseStudentDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<ResponseStudentDTO>>> GetAllByTenantId(
            [FromQuery] int? tenantId,
            [FromQuery] int? classId,
            [FromQuery] string? search)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")?.Value!);
                var students = await _studentServices.GetAll(tenantId, classId, userId, search);
                return Ok(students);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, new { message = ex.Message });
            }
        }

        [HttpGet("{id}")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseStudentDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<ResponseStudentDTO>>> GetOneById(int id)
        {
            try
            {
                var student = await _studentServices.GetOneById(id);
                return Ok(student);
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

        [HttpDelete("{id}")]
        [Authorize]
        [ProducesResponseType(typeof(void), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult> DeleteOneById(int id)
        {
            try
            {
                await _studentServices.DeleteOne(id);
                return Ok("Student Successfully Deleted");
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
        [ProducesResponseType(typeof(ResponseStudentDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResponseStudentDTO>> UpdateOne(int id, [FromBody] UpdateStudentDTO updateStudentDTO)
        {
            try
            {
                var student = await _studentServices.UpdateOne(id, updateStudentDTO);
                return Ok(student);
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

        [HttpPost("{id}/additional-classes")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseStudentDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ResponseStudentDTO>> AssignAdditionalClasses(
            int id,
            [FromBody] AssignAdditionalClassesDTO dto)
        {
            try
            {
                var student =
                    await _studentServices.AssignAdditionalClasses(id, dto);
                return Ok(student);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(
                    (int)HttpStatusCode.InternalServerError,
                    new { message = ex.Message }
                );
            }
        }

        [HttpGet("me/{tenantId}")]
        [Authorize]
        [ProducesResponseType(typeof(ResponseStudentDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ResponseStudentDTO>> GetCurrentStudent(int tenantId)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")?.Value!);
                var student = await _studentServices.GetByUserAndTenant(userId, tenantId);
                return Ok(student);
            }
            catch (HttpResponseError ex)
            {
                return StatusCode((int)ex.StatusCode, new { message = ex.Message });
            }
        }

        [HttpGet("pending-payment/{tenantId}")]
        [Authorize]
        [ProducesResponseType(typeof(List<ResponseStudentDTO>),StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(HttpMessage),StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(HttpMessage),StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(HttpMessage),StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<ResponseStudentDTO>>> GetPendingPaymentStudents(
            int tenantId,
            [FromQuery] string? search)
        {
            try
            {
                var userId = int.Parse(User.FindFirst("id")?.Value!);

                var students =
                    await _studentServices.GetPendingPaymentStudents(
                        tenantId,
                        userId,
                        search
                    );

                return Ok(students);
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
    }
}
