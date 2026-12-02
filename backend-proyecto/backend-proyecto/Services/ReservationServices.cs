using AutoMapper;
using backend_proyecto.Enums;
using backend_proyecto.Models;
using backend_proyecto.Models.DTOs;
using backend_proyecto.Repositories;
using backend_proyecto.Services.Observer;
using backend_proyecto.Utils;
using backend_proyecto.Utils.Errors;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace backend_proyecto.Services
{
    public class ReservationServices
    {
        private readonly IReservationRepository _reservationRepository;
        private readonly IClassRepository _classRepository;
        private readonly IStudentRepository _studentRepository;
        private readonly ITenantRepository _tenantRepository;
        private readonly IStudentPlanRepository _studentPlanRepository;
        private readonly IMapper _mapper;
        private readonly IWaitlistSubject _waitlistSubject;
        private readonly PermissionServices _permissionServices;
        private readonly ReservationValidationServices _reservationValidationServices;
        private readonly CurrentTenantService _currentTenantService;
        public ReservationServices(
            IReservationRepository reservationRepository,
            IClassRepository classRepository,
            IStudentRepository studentRepository,
            ITenantRepository tenantRepository,
            IStudentPlanRepository studentPlanRepository,
            IMapper mapper,
            IWaitlistSubject waitlistSubject,
            PermissionServices permissionServices,
            ReservationValidationServices reservationValidationServices,
            CurrentTenantService currentTenantService)
        {
            _reservationRepository = reservationRepository;
            _classRepository = classRepository;
            _studentRepository = studentRepository;
            _tenantRepository = tenantRepository;
            _studentPlanRepository = studentPlanRepository;
            _mapper = mapper;
            _waitlistSubject = waitlistSubject;
            _permissionServices = permissionServices;
            _reservationValidationServices = reservationValidationServices;
            _currentTenantService = currentTenantService;
        }

        public async Task<List<ResponseReservationDTO>> CreateMultiple(
            BulkCreateReservationDTO bulkDTO)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_CREATE
            );

            var tenantId = _currentTenantService.GetRequiredTenantId();
            if (bulkDTO.TenantId != tenantId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No tenés acceso a este tenant"
                );
            }

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId,
                t => t.Professors
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró un tenant con el Id = '{bulkDTO.TenantId}'"
                );
            }

            var classEntity = await _classRepository.GetOneAsync(
                c => c.Id == bulkDTO.ClassId,
                c => c.Activity
            );

            if (classEntity == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró una clase con el Id = '{bulkDTO.ClassId}'"
                );
            }

            if (classEntity.TenantId != tenantId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "La clase no pertenece a este tenant"
                );
            }

            var nowLocal = TimeHelper.Now();

            if (classEntity.Date < DateOnly.FromDateTime(nowLocal))
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No puedes reservar clases pasadas"
                );
            }

            if (classEntity.Date == DateOnly.FromDateTime(nowLocal))
            {
                var classDateTime =
                    classEntity.Date.ToDateTime(
                        classEntity.StartTime
                    );

                if (classDateTime < nowLocal)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "No puedes reservar una clase que ya pasó"
                    );
                }
            }

            if (
                bulkDTO.StudentIds == null ||
                bulkDTO.StudentIds.Count == 0
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Debe haber al menos un Alumno"
                );
            }

            var reservations = new List<Reservation>();
            var errors = new List<string>();
            var userId = _currentTenantService.GetRequiredUserId();
            var isProfessor = tenant.Professors.Any(
                professor => professor.UserId == userId
            );

            foreach (var studentId in bulkDTO.StudentIds)
            {
                var student =
                    await _studentRepository.GetOneAsync(
                        s => s.Id == studentId,
                        s => s.User
                    );

                if (student == null)
                {
                    errors.Add(
                        $"Alumno {studentId}: No encontrado"
                    );
                    continue;
                }

                if (student.TenantId != tenantId)
                {
                    var studentName = $"{student.Name} {student.Surname}".Trim();
                    errors.Add(
                        $"Alumno {studentName}: " +
                        "No pertenece a este tenant"
                    );
                    continue;
                }

                var reservationOrigin =
                    ReservationOriginResolver.Resolve(
                        userId,
                        tenant.OwnerUserId,
                        isProfessor,
                        student.UserId
                    );

                var existingReservation =
                    await _reservationRepository.GetOneAsync(
                        r =>
                            r.ClassId == bulkDTO.ClassId &&
                            r.StudentId == studentId
                    );

                var studentDisplayName = $"{student.Name} {student.Surname}".Trim();

                if (existingReservation != null)
                {
                    errors.Add(
                        $"Alumno {studentDisplayName}: " +
                        "Ya tiene una reserva en esta clase"
                    );
                    continue;
                }

                var reservationsCount =
                    await _reservationRepository.CountAsync(
                        r => r.ClassId == bulkDTO.ClassId
                    );

                if (reservationsCount >= classEntity.MaxCapacity)
                {
                    errors.Add(
                        $"Alumno {studentDisplayName}: " +
                        "La clase está llena"
                    );
                    continue;
                }

                var validationError =
                    await _reservationValidationServices.ValidateStudentForClass(
                        student,
                        classEntity
                    );

                if (validationError != null)
                {
                    errors.Add(validationError);
                    continue;
                }

                reservations.Add(
                    new Reservation
                    {
                        ClassId = bulkDTO.ClassId,
                        TenantId = tenantId,
                        StudentId = studentId,
                        ReservationDate = DateTime.UtcNow,
                        ReservationStatus =
                            ReservationStatus.PENDING,
                        ReservationOrigin = reservationOrigin
                    }
                );
            }

            if (errors.Any())
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    string.Join(" | ", errors)
                );
            }

            if (!reservations.Any())
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No se pudo agregar ningún alumno"
                );
            }

            foreach (var reservation in reservations)
            {
                await _reservationRepository.CreateOneAsync(
                    reservation
                );
            }

            return _mapper.Map<List<ResponseReservationDTO>>(
                reservations
            );
        }

        private async Task UpdateCompletedReservations(
            DateOnly? startDate = null,
            DateOnly? endDate = null,
            int? tenantId = null)
        {
            var now = TimeHelper.Now();
            var today = DateOnly.FromDateTime(now);
            var currentTime = TimeOnly.FromDateTime(now);

            IQueryable<Reservation> query = _reservationRepository.Query()
                .Include(r => r.Class)
                .Where(r =>
                        r.ReservationStatus !=
                            ReservationStatus.COMPLETED &&
                        r.ReservationStatus !=
                            ReservationStatus.ABSENT &&
                        (
                            r.Class.Date < today ||
                            (
                                r.Class.Date == today &&
                                r.Class.StartTime <= currentTime
                            )
                        )
                    );

            if (startDate.HasValue && endDate.HasValue)
            {
                query = query.Where(r =>
                    r.Class.Date >= startDate.Value &&
                    r.Class.Date < endDate.Value
                );
            }

            if (tenantId.HasValue)
            {
                query = query.Where(r =>
                    r.TenantId == tenantId.Value &&
                    r.Class.TenantId == tenantId.Value
                );
            }

            var reservations = await query.ToListAsync();

            foreach (var reservation in reservations)
            {
                reservation.ReservationStatus =
                    ReservationStatus.COMPLETED;
            }

            if (reservations.Any())
            {
                await _reservationRepository.UpdateRangeAsync(
                    reservations
                );
            }
        }

        public async Task<ResponseReservationDTO> GetById(int id)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_READ
            );

            await UpdateCompletedReservations();

            var reservation =
                await _reservationRepository.GetOneAsync(
                    r => r.Id == id,
                    r => r.Class,
                    r => r.Student,
                    r => r.Tenant
                );

            if (reservation == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró una reserva con el Id = '{id}'"
                );
            }

            return _mapper.Map<ResponseReservationDTO>(
                reservation
            );
        }

        public async Task<List<ResponseReservationDTO>> GetByClassId(
            int classId)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_READ
            );

            await UpdateCompletedReservations();

            var reservations =
                await _reservationRepository.Query()
                    .Where(r => r.ClassId == classId)
                    .Include(r => r.Class)
                    .Include(r => r.Student)
                    .Include(r => r.Tenant)
                    .ToListAsync();

            return _mapper.Map<List<ResponseReservationDTO>>(
                reservations
            );
        }

        public async Task<ResponseReservationDTO> GetByClassAndStudent(
            int classId,
            int studentId)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_READ
            );

            await UpdateCompletedReservations();

            var reservation =
                await _reservationRepository.GetOneAsync(
                    r =>
                        r.ClassId == classId &&
                        r.StudentId == studentId,
                    r => r.Class,
                    r => r.Student,
                    r => r.Tenant
                );

            if (reservation == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "El alumno no tiene una reserva en esta clase"
                );
            }

            return _mapper.Map<ResponseReservationDTO>(
                reservation
            );
        }

        public async Task<List<ResponseReservationDTO>> GetByStudentId(
            int studentId,
            int? month = null,
            int? year = null,
            bool includeAllStatuses = false)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_READ
            );

            if (month.HasValue != year.HasValue)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El mes y el año deben especificarse juntos"
                );
            }

            var query = _reservationRepository.Query()
                .Where(r => r.StudentId == studentId);

            if (month.HasValue && year.HasValue)
            {
                if (
                    month.Value < 1 ||
                    month.Value > 12 ||
                    year.Value < 1 ||
                    year.Value > 9999 ||
                    (year.Value == 9999 && month.Value == 12)
                )
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "El mes o el año solicitado no es válido"
                    );
                }

                var startDate = new DateOnly(year.Value, month.Value, 1);
                var endDate = startDate.AddMonths(1);
                var tenantId = _currentTenantService.GetRequiredTenantId();

                await UpdateCompletedReservations(
                    startDate,
                    endDate,
                    tenantId
                );

                query = query.Where(r =>
                    r.TenantId == tenantId &&
                    r.Student.TenantId == tenantId &&
                    r.Class.TenantId == tenantId &&
                    r.Class.Date >= startDate &&
                    r.Class.Date < endDate
                );

                if (!includeAllStatuses)
                {
                    query = query.Where(r =>
                        r.ReservationStatus == ReservationStatus.COMPLETED
                    );
                }
            }
            else
            {
                await UpdateCompletedReservations();
            }

            var reservations =
                await query
                    .Include(r => r.Class)
                        .ThenInclude(c => c.Activity)
                    .Include(r => r.Class)
                        .ThenInclude(c => c.Professor)
                            .ThenInclude(p => p.User)
                    .Include(r => r.Student)
                    .Include(r => r.Tenant)
                    .ToListAsync();

            return _mapper.Map<List<ResponseReservationDTO>>(
                reservations
            );
        }

        public async Task<List<ResponseReservationDTO>> GetMyAbsences()
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_READ
            );

            var tenantId = _currentTenantService.GetRequiredTenantId();
            var userId = _currentTenantService.GetRequiredUserId();
            var student = await _studentRepository.GetOneAsync(s =>
                s.UserId == userId &&
                s.TenantId == tenantId
            );

            if (student == null)
            {
                return new List<ResponseReservationDTO>();
            }

            var reservations = await _reservationRepository.Query()
                .Where(r =>
                    r.StudentId == student.Id &&
                    r.TenantId == tenantId &&
                    r.Class.TenantId == tenantId &&
                    r.Student.TenantId == tenantId &&
                    r.ReservationStatus == ReservationStatus.ABSENT
                )
                .Include(r => r.Class)
                    .ThenInclude(c => c.Activity)
                .Include(r => r.Class)
                    .ThenInclude(c => c.Professor)
                        .ThenInclude(p => p.User)
                .Include(r => r.Student)
                .Include(r => r.Tenant)
                .ToListAsync();

            return _mapper.Map<List<ResponseReservationDTO>>(reservations);
        }

        private async Task<Reservation> GetAttendanceReservation(
            int classId,
            int reservationId)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_CHANGE_STATUS
            );

            var tenantId = _currentTenantService.GetRequiredTenantId();
            var userId = _currentTenantService.GetRequiredUserId();
            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId,
                t => t.Professors
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio de la reserva"
                );
            }

            var isOwner = tenant.OwnerUserId == userId;
            var isProfessor = tenant.Professors.Any(
                professor => professor.UserId == userId
            );
            if (!isOwner && !isProfessor)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "Solo el dueño o un profesor autorizado puede modificar la asistencia"
                );
            }

            var reservation = await _reservationRepository.GetOneAsync(
                r => r.Id == reservationId && r.ClassId == classId,
                r => r.Class,
                r => r.Student
            );

            if (reservation == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró una reserva con el Id = '{reservationId}'"
                );
            }

            if (
                reservation.TenantId != tenantId ||
                reservation.Class.TenantId != tenantId ||
                reservation.Student.TenantId != tenantId
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No tenés acceso a esta reserva"
                );
            }

            var classStart = reservation.Class.Date.ToDateTime(
                reservation.Class.StartTime
            );
            if (classStart > TimeHelper.Now())
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No se puede modificar la asistencia antes del inicio de la clase"
                );
            }

            return reservation;
        }

        public async Task<ResponseReservationDTO> MarkAbsent(
            int classId,
            int reservationId)
        {
            var reservation = await GetAttendanceReservation(
                classId,
                reservationId
            );

            if (reservation.ReservationStatus == ReservationStatus.ABSENT)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "La ausencia de esta reserva ya fue registrada"
                );
            }

            reservation.ReservationStatus = ReservationStatus.ABSENT;
            await _reservationRepository.UpdateOneAsync(reservation);

            return _mapper.Map<ResponseReservationDTO>(reservation);
        }

        public async Task<ResponseReservationDTO> MarkPresent(
            int classId,
            int reservationId)
        {
            var reservation = await GetAttendanceReservation(
                classId,
                reservationId
            );

            if (reservation.ReservationStatus != ReservationStatus.ABSENT)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Solo se puede corregir una reserva que esté marcada como ausente"
                );
            }

            reservation.ReservationStatus = ReservationStatus.COMPLETED;
            await _reservationRepository.UpdateOneAsync(reservation);

            return _mapper.Map<ResponseReservationDTO>(reservation);
        }

        public async Task DeleteOne(int id)
        {
            await _permissionServices.CheckPermission(
                Permissions.RESERVATION_DELETE
            );

            var tenantId = _currentTenantService.GetRequiredTenantId();
            var userId = _currentTenantService.GetRequiredUserId();

            var reservation =
                await _reservationRepository.GetOneAsync(
                    r => r.Id == id,
                    r => r.Class,
                    r => r.Student
                );

            if (reservation == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró una reserva con el Id = '{id}'"
                );
            }

            if (
                reservation.TenantId != tenantId ||
                reservation.Class.TenantId != tenantId ||
                reservation.Student.TenantId != tenantId
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No tenés acceso a esta reserva"
                );
            }

            if (
                reservation.ReservationStatus ==
                ReservationStatus.COMPLETED
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No puedes salir de una clase que ya finalizó"
                );
            }

            if (reservation.ReservationStatus == ReservationStatus.ABSENT)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "No se puede eliminar una reserva con ausencia registrada"
                );
            }

            var now = TimeHelper.Now();

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId,
                t => t.Professors
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio de la reserva"
                );
            }

            var isOwner = tenant.OwnerUserId == userId;
            var isProfessor = tenant.Professors.Any(
                professor => professor.UserId == userId
            );
            var student = await _studentRepository.GetOneAsync(
                s => s.UserId == userId && s.TenantId == tenantId
            );

            if (
                student != null &&
                !isProfessor &&
                reservation.StudentId != student.Id
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "Solo podés cancelar tus propias reservas"
                );
            }

            if (!isOwner)
            {
                var deadlineMinutes =
                    tenant.CancellationDeadlineMinutes > 0
                        ? tenant.CancellationDeadlineMinutes
                        : 20;

                var classStart =
                    reservation.Class.Date.ToDateTime(
                        reservation.Class.StartTime
                    );

                if (!CanCancelReservation(
                    now,
                    classStart,
                    deadlineMinutes))
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        $"No podés cancelar una reserva con menos de {deadlineMinutes} minutos de anticipación."
                    );
                }
            }

            var wasFull =
                await _reservationRepository.CountAsync(
                    r => r.ClassId == reservation.ClassId
                ) >= reservation.Class.MaxCapacity;

            await _reservationRepository.DeleteOneAsync(
                reservation
            );

            if (wasFull)
            {
                await _waitlistSubject.Notify(
                    reservation.Class.Id
                );
            }
        }

        public static bool CanCancelReservation(
            DateTime now,
            DateTime classStart,
            int cancellationDeadlineMinutes)
        {
            var deadlineMinutes =
                cancellationDeadlineMinutes > 0
                    ? cancellationDeadlineMinutes
                    : 20;

            return now < classStart.AddMinutes(
                -deadlineMinutes
            );
        }
    }
}