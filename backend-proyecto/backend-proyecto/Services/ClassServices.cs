using AutoMapper;
using backend_proyecto.Config;
using backend_proyecto.Enums;
using backend_proyecto.Models;
using backend_proyecto.Models.DTOs;
using backend_proyecto.Repositories;
using backend_proyecto.Utils;
using backend_proyecto.Utils.Errors;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace backend_proyecto.Services
{
    public class ClassServices
    {
        private readonly IClassRepository _classRepository;
        private readonly ITenantRepository _tenantRepository;
        private readonly IMapper _mapper;
        private readonly IActivityRepository _activityRepository;
        private readonly IProfessorRepository _professorRepository;
        private readonly IReservationRepository _reservationRepository; 
        private readonly PermissionServices _permissionServices;
        private readonly CurrentTenantService _currentTenantService;
        private readonly ApplicationDbContext _context;

        public ClassServices(IClassRepository classRepository, ITenantRepository tenantRepository, IMapper mapper, IActivityRepository activityRepository, IProfessorRepository professorRepository, IReservationRepository reservationRepository, PermissionServices permissionServices, CurrentTenantService currentTenantService, ApplicationDbContext context)
        {
            _classRepository = classRepository;
            _tenantRepository = tenantRepository;
            _mapper = mapper;
            _activityRepository = activityRepository;
            _professorRepository = professorRepository;
            _reservationRepository = reservationRepository;
            _permissionServices = permissionServices;
            _currentTenantService = currentTenantService;
            _context = context;
        }

        public async Task<List<ResponseClassDTO>> GetClassesByDate(DateOnly date, int userId)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_READ);
            var tenantId = _currentTenantService.GetRequiredTenantId();

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId,
                t => t.Students,
                t => t.Professors 
            );

            if (tenant == null)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound, $"No se encontró un tenant con el Id = '{tenantId}'");
            }

            var hasAccess =
                tenant.OwnerUserId == userId ||
                tenant.Professors.Any(p => p.UserId == userId) ||
                tenant.Students.Any(s => s.UserId == userId);

            if (!hasAccess)
            {
                throw new HttpResponseError(HttpStatusCode.Forbidden, "No tenés acceso a este tenant");
            }

            var classes = await _classRepository.Query()
                .Where(c => c.TenantId == tenantId && c.Date == date)
                .OrderBy(c => c.StartTime)
                .Include(c => c.Activity)
                .Include(c => c.Professor)
                    .ThenInclude(p => p.User)
                .ToListAsync();

            var canViewStudentOriginReservation =
                tenant.OwnerUserId == userId ||
                tenant.Professors.Any(p => p.UserId == userId);
            var currentStudentId = canViewStudentOriginReservation
                ? null
                : tenant.Students
                    .Where(student => student.UserId == userId)
                    .Select(student => (int?)student.Id)
                    .FirstOrDefault();
            var classIds = classes
                .Select(classEntity => classEntity.Id)
                .ToArray();
            var reservationSummaries = await _reservationRepository.Query()
                .Where(reservation =>
                    reservation.TenantId == tenantId &&
                    classIds.Contains(reservation.ClassId)
                )
                .GroupBy(reservation => reservation.ClassId)
                .Select(group => new
                {
                    ClassId = group.Key,
                    ReservationsCount = group.Count(),
                    HasStudentOriginReservation = group.Any(reservation =>
                        reservation.ReservationOrigin ==
                        ReservationOrigin.Student
                    ),
                    IsCurrentStudentEnrolled =
                        currentStudentId.HasValue &&
                        group.Any(reservation =>
                            reservation.StudentId == currentStudentId.Value
                        )
                })
                .ToDictionaryAsync(summary => summary.ClassId);

            var response = classes.Select(classEntity =>
            {
                var classDTO = _mapper.Map<ResponseClassDTO>(classEntity);

                if (reservationSummaries.TryGetValue(
                    classEntity.Id,
                    out var summary))
                {
                    classDTO.ReservationsCount = summary.ReservationsCount;
                    classDTO.AvailableSpots =
                        classEntity.MaxCapacity - summary.ReservationsCount;
                    classDTO.HasStudentOriginReservation =
                        canViewStudentOriginReservation &&
                        summary.HasStudentOriginReservation;
                    classDTO.IsCurrentStudentEnrolled =
                        currentStudentId.HasValue &&
                        summary.IsCurrentStudentEnrolled;
                }
                else
                {
                    classDTO.ReservationsCount = 0;
                    classDTO.AvailableSpots = classEntity.MaxCapacity;
                }

                return classDTO;
            }).ToList();

            return response;
        }

        public async Task<bool> HasClasses(int userId)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_READ);
            var tenantId = _currentTenantService.GetRequiredTenantId();

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId,
                t => t.Students,
                t => t.Professors
            );

            if (tenant == null)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound, $"No se encontró un tenant con el Id = '{tenantId}'");
            }

            var hasAccess =
                tenant.OwnerUserId == userId ||
                tenant.Professors.Any(p => p.UserId == userId) ||
                tenant.Students.Any(s => s.UserId == userId);

            if (!hasAccess)
            {
                throw new HttpResponseError(HttpStatusCode.Forbidden, "No tenés acceso a este tenant");
            }

            return await _classRepository.Query()
                .AnyAsync(c => c.TenantId == tenantId);
        }

        public async Task<ResponseClassDTO> CreateOne(CreateClassDTO createClassDTO)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_CREATE);
            var tenantId = _currentTenantService.GetRequiredTenantId();

            if (createClassDTO.TenantId != tenantId)
            {
                throw new HttpResponseError(HttpStatusCode.Forbidden, "No tenés acceso a este tenant");
            }

            var activity = await _activityRepository.GetOneAsync(a => a.Id == createClassDTO.ActivityId);
            if (activity == null || activity.TenantId != tenantId)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound,
                    $"No se encontró una actividad con el Id = '{createClassDTO.ActivityId}'");
            }

            var professor = await _professorRepository.GetOneAsync(p => p.Id == createClassDTO.ProfessorId);
            if (professor == null || professor.TenantId != tenantId)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound,
                    $"No se encontró un profesor con el Id = '{createClassDTO.ProfessorId}'");
            }

            var tenant = await _tenantRepository.GetOneAsync(t => t.Id == tenantId);
            if (tenant == null)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound,
                    $"No se encontró un tenant con el Id = '{tenantId}'");
            }

            // Validar que la clase no sea en el pasado
            var now = TimeHelper.Now();
            var classDate = createClassDTO.Date;
            var classTime = createClassDTO.StartTime;

            if (classDate < DateOnly.FromDateTime(now))
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest,
                    $"No se puede crear una clase para un día anterior = '{createClassDTO.Date}'");
            }

            if (classDate == DateOnly.FromDateTime(now))
            {
                var classDateTime = classDate.ToDateTime(classTime);
                if (classDateTime < now)
                {
                    throw new HttpResponseError(HttpStatusCode.BadRequest,
                        "No puedes crear una clase para una hora que ya pasó");
                }
            }

            if (createClassDTO.StartTime >= createClassDTO.EndTime)
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest,
                    $"La hora de inicio debe ser menor a la hora del fin = Hora inicio: '{createClassDTO.StartTime}', Hora fin: '{createClassDTO.EndTime}'");
            }

            if (createClassDTO.MaxCapacity <= 0)
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest,
                    $"La capacidad máxima no debe ser menor o igual a cero = '{createClassDTO.MaxCapacity}'");
            }

            // Validar conflicto de horario del profesor
            var conflict = await _classRepository.ExistsScheduleConflict(createClassDTO, null);
            if (conflict)
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest,
                    $"El profesor ya tiene una clase en ese horario");
            }

            var classMapped = _mapper.Map<Class>(createClassDTO);

            classMapped.TenantId = tenantId;
            classMapped.ActivityName = activity.Name;

            await _classRepository.CreateOneAsync(classMapped);

            // Volver a buscar la clase con sus relaciones
            var createdClass = await _classRepository.GetOneAsync(
                c => c.Id == classMapped.Id,
                c => c.Activity,
                c => c.Professor,
                c => c.Reservations
            );

            return _mapper.Map<ResponseClassDTO>(createdClass);
        }

        public async Task DeleteOne(int id)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_DELETE);

            var classModel = await _classRepository.GetOneAsync(c => c.Id == id, c => c.Reservations);
            if(classModel == null)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound, $"No se encontró una clase con el Id = '{id}'");
            }

            if (classModel.Reservations.Count > 0)
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest, $"No se puede eliminar una clase con reservas dentro");
            }

            var classStart = classModel.Date.ToDateTime(classModel.StartTime);

            if (classStart < TimeHelper.Now())
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No se puede eliminar una clase que ya comenzó"
                );
            }

            await _classRepository.DeleteOneAsync(classModel);
        }

        public async Task<ResponseClassDTO> UpdateOne(int id, UpdateClassDTO updateClassDTO)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_UPDATE);

            var classEntity = await _classRepository.GetOneAsync(c => c.Id == id, c => c.Activity, c => c.Professor, c => c.Reservations);
            if (classEntity == null)
            {
                throw new HttpResponseError(HttpStatusCode.NotFound, $"No se encontró una clase con el Id = '{id}'");
            }

            var classStart = classEntity.Date.ToDateTime(classEntity.StartTime);

            if (classStart <= TimeHelper.Now())
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No se puede actualizar una clase que ya comenzó"
                );
            }

            if (updateClassDTO.ActivityId != null)
            {
                var activity = await _activityRepository.GetOneAsync(a => a.Id == updateClassDTO.ActivityId);
                if (activity == null)
                {
                    throw new HttpResponseError(HttpStatusCode.NotFound, $"No se encontró una actividad con el Id = '{updateClassDTO.ActivityId}'");
                }
                classEntity.ActivityId = activity.Id;
                classEntity.ActivityName = activity.Name;
            }

            if (updateClassDTO.ProfessorId != null)
            {
                var professor = await _professorRepository.GetOneAsync(p => p.Id == updateClassDTO.ProfessorId);
                if (professor == null)
                {
                    throw new HttpResponseError(HttpStatusCode.NotFound, $"No se encontró un profesor con el Id = '{updateClassDTO.ProfessorId}'");
                }
            }

            if (updateClassDTO.Date != null)
            {
                if (updateClassDTO.Date < DateOnly.FromDateTime(TimeHelper.Now()))
                {
                    throw new HttpResponseError(HttpStatusCode.BadRequest, $"No se puede asignar una clase a un día anterior = '{updateClassDTO.Date}'");
                }
            }

            if (updateClassDTO.StartTime != null && updateClassDTO.EndTime != null)
            {
                if (updateClassDTO.StartTime >= updateClassDTO.EndTime)
                {
                    throw new HttpResponseError(HttpStatusCode.BadRequest, $"La hora de inicio debe ser menor a la hora de fin");
                }
            }

            if (updateClassDTO.MaxCapacity != null && updateClassDTO.MaxCapacity <= 0)
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest, $"La capacidad máxima no puede ser menor o igual a 0");
            }
            if (updateClassDTO.MaxCapacity != null && updateClassDTO.MaxCapacity < classEntity.Reservations.Count)
            {
                throw new HttpResponseError(HttpStatusCode.BadRequest, $"La capacidad máxima no puede ser menor a las reservas ya creadas");
            }

            if (updateClassDTO.ProfessorId != null ||
                updateClassDTO.Date != null ||
                updateClassDTO.StartTime != null ||
                updateClassDTO.EndTime != null)
            {
                var dtoForValidation = new CreateClassDTO
                {
                    ProfessorId = updateClassDTO.ProfessorId ?? classEntity.ProfessorId,
                    Date = updateClassDTO.Date ?? classEntity.Date,
                    StartTime = updateClassDTO.StartTime ?? classEntity.StartTime,
                    EndTime = updateClassDTO.EndTime ?? classEntity.EndTime,
                    ActivityId = updateClassDTO.ActivityId ?? classEntity.ActivityId,
                    TenantId = classEntity.TenantId,
                    MaxCapacity = updateClassDTO.MaxCapacity ?? classEntity.MaxCapacity
                };

                var conflict = await _classRepository.ExistsScheduleConflict(dtoForValidation, id);
                if (conflict)
                {
                    throw new HttpResponseError(HttpStatusCode.BadRequest, $"El profesor ya tiene una clase en ese horario");
                }
            }

            _mapper.Map(updateClassDTO, classEntity);
            await _classRepository.UpdateOneAsync(classEntity);

            classEntity = await _classRepository.Query()
                .Where(c => c.Id == id)
                .Include(c => c.Activity)
                .Include(c => c.Professor)
                    .ThenInclude(p => p.User)
                .Include(c => c.Reservations)
                .FirstOrDefaultAsync();

            return _mapper.Map<ResponseClassDTO>(classEntity);
        }
        public async Task<List<ResponseClassStudentDTO>> GetStudentsByClass(int classId)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_READ);

            var classEntity = await _classRepository.GetOneAsync(c => c.Id == classId);

            if (classEntity == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró una clase con Id = '{classId}'");
            }

            var reservations = await _reservationRepository.Query()
             .Where(r => r.ClassId == classId)
             .Include(r => r.Student)
                 .ThenInclude(s => s.User)
             .ToListAsync();

            return _mapper.Map<List<ResponseClassStudentDTO>>(reservations);
        }

        public async Task DeleteMany(List<int> classIds)
        {
            await _permissionServices.CheckPermission(Permissions.CLASS_DELETE);

            var tenantId = _currentTenantService.GetRequiredTenantId();

            if (classIds == null || classIds.Count == 0)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Debés seleccionar al menos una clase para eliminar."
                );
            }

            var ids = classIds.Distinct().ToList();

            var classes = await _classRepository.Query()
                .Where(c => ids.Contains(c.Id) && c.TenantId == tenantId)
                .Include(c => c.Reservations)
                .ToListAsync();

            if (classes.Count != ids.Count)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "Una o más clases no existen o no pertenecen a este tenant."
                );
            }

            var now = TimeHelper.Now();

            foreach (var classModel in classes)
            {
                var classStart = classModel.Date.ToDateTime(classModel.StartTime);

                if (classStart < now)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        $"No se puede eliminar porque una o mas clases ya terminó."
                    );
                }
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                foreach (var classModel in classes)
                {
                    foreach (var reservation in classModel.Reservations.ToList())
                    {
                        await _reservationRepository.DeleteOneAsync(reservation);
                    }
                }

                foreach (var classModel in classes)
                {
                    await _classRepository.DeleteOneAsync(classModel);
                }

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
    }
}
