using AutoMapper;
using backend_proyecto.Config;
using backend_proyecto.Enums;
using backend_proyecto.Models;
using backend_proyecto.Models.DTOs;
using backend_proyecto.Repositories;
using backend_proyecto.Utils;
using backend_proyecto.Utils.Errors;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using System.Net;

namespace backend_proyecto.Services
{
    public class PaymentServices
    {
        private readonly IPaymentRepository _paymentRepository;
        private readonly IUserRepository _userRepository;
        private readonly IMapper _mapper;
        private readonly IStudentPlanRepository _studentPlanRepository;
        private readonly ITenantPlanRepository _tenantPlanRepository;
        private readonly ITenantRepository _tenantRepository;
        private readonly MercadoPagoServices _mercadoPagoServices;
        private readonly PermissionServices _permissionServices;
        private readonly IStudentRepository _studentRepository;
        private readonly IAdminRepository _adminRepository;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ApplicationDbContext _db;
        private readonly TenantSubscriptionService _tenantSubscriptionService;
        private readonly TenantCapacityService _tenantCapacityService;

        public PaymentServices(
            IPaymentRepository paymentRepository,
            IUserRepository userRepository,
            IMapper mapper,
            IStudentPlanRepository studentPlanRepository,
            ITenantPlanRepository tenantPlanRepository,
            ITenantRepository tenantRepository,
            MercadoPagoServices mercadoPagoServices,
            PermissionServices permissionServices,
            IStudentRepository studentRepository,
            IAdminRepository adminRepository,
            IHttpContextAccessor httpContextAccessor,
            ApplicationDbContext db,
            TenantSubscriptionService tenantSubscriptionService,
            TenantCapacityService tenantCapacityService,
            ILogger<PaymentServices> logger)
        {
            _paymentRepository = paymentRepository;
            _userRepository = userRepository;
            _mapper = mapper;
            _studentPlanRepository = studentPlanRepository;
            _tenantPlanRepository = tenantPlanRepository;
            _tenantRepository = tenantRepository;
            _mercadoPagoServices = mercadoPagoServices;
            _permissionServices = permissionServices;
            _studentRepository = studentRepository;
            _adminRepository = adminRepository;
            _httpContextAccessor = httpContextAccessor;
            _db = db;
            _tenantSubscriptionService = tenantSubscriptionService;
            _tenantCapacityService = tenantCapacityService;
        }

        // =========================================================
        // RANGO DEL MES
        // =========================================================

        private static (DateTime Start, DateTime End) GetMonthRange(
            int year,
            int month)
        {
            if (year < 2000 || year > 2100)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El año no es válido."
                );
            }

            if (month < 1 || month > 12)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El mes debe estar entre 1 y 12."
                );
            }

            var start = new DateTime(
                year,
                month,
                1,
                0,
                0,
                0,
                DateTimeKind.Utc
            );

            return (
                start,
                start.AddMonths(1)
            );
        }

        // =========================================================
        // MAPEAR PAGOS CON NOMBRE DEL PLAN
        // =========================================================

        private async Task<List<ResponsePaymentDTO>> MapPaymentsWithPlanName(
            List<Payment> payments)
        {
            var result = _mapper.Map<List<ResponsePaymentDTO>>(payments);

            var studentPlanIds = payments
                .Where(p => p.PlanType == PlanType.STUDENT)
                .Select(p => p.PlanId)
                .Distinct()
                .ToList();

            var tenantPlanIds = payments
                .Where(p => p.PlanType == PlanType.TENANT)
                .Select(p => p.PlanId)
                .Distinct()
                .ToList();

            var studentPlans = studentPlanIds.Count > 0
                ? await _studentPlanRepository.GetAllAsync(
                    p => studentPlanIds.Contains(p.Id)
                )
                : new List<StudentPlan>();

            var tenantPlans = tenantPlanIds.Count > 0
                ? await _tenantPlanRepository.GetAllAsync(
                    p => tenantPlanIds.Contains(p.Id)
                )
                : new List<TenantPlan>();

            var studentPlanNames = studentPlans.ToDictionary(
                p => p.Id,
                p => p.Name
            );

            var tenantPlanNames = tenantPlans.ToDictionary(
                p => p.Id,
                p => p.Name
            );

            foreach (var payment in result)
            {
                if (
                    payment.PlanType == PlanType.STUDENT &&
                    studentPlanNames.TryGetValue(
                        payment.PlanId,
                        out var studentPlanName)
                )
                {
                    payment.PlanName = studentPlanName;
                }
                else if (
                    payment.PlanType == PlanType.TENANT &&
                    tenantPlanNames.TryGetValue(
                        payment.PlanId,
                        out var tenantPlanName)
                )
                {
                    payment.PlanName = tenantPlanName;
                }
            }

            return result;
        }

        private async Task<List<Payment>> GetPaymentRecordsAsync(
            Expression<Func<Payment, bool>> filter,
            string? search,
            params Expression<Func<Payment, object>>[] includes)
        {
            IQueryable<Payment> query = _paymentRepository
                .Query()
                .Where(filter)
                .SearchPayers(search);

            foreach (var include in includes)
            {
                query = query.Include(include);
            }

            return await query.ToListAsync();
        }

        private Task<Student?> GetStudentForPayment(Payment payment)
        {
            if (payment.StudentId.HasValue)
            {
                return _studentRepository.GetOneAsync(
                    s =>
                        s.Id == payment.StudentId.Value &&
                        s.TenantId == payment.TenantId
                );
            }

            if (payment.UserId.HasValue)
            {
                return _studentRepository.GetOneAsync(
                    s =>
                        s.UserId == payment.UserId.Value &&
                        s.TenantId == payment.TenantId
                );
            }

            return Task.FromResult<Student?>(null);
        }

        // =========================================================
        // MIS PAGOS
        // =========================================================

        public async Task<List<ResponsePaymentDTO>> GetAllByIdUser(
            int userId,
            int year,
            int month,
            string? search = null)
        {
            var user = await _userRepository.GetOneAsync(
                u => u.Id == userId
            );

            if (user == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró un usuario con el Id = '{userId}'"
                );
            }

            var (startOfMonth, startOfNextMonth) =
                GetMonthRange(year, month);

            var payments = await GetPaymentRecordsAsync(
                p =>
                    p.UserId == userId &&
                    p.PaymentDate >= startOfMonth &&
                    p.PaymentDate < startOfNextMonth,
                search,
                p => p.User,
                p => p.Student,
                p => p.Tenant
            );

            return await MapPaymentsWithPlanName(payments);
        }

        // =========================================================
        // PAGOS DEL NEGOCIO
        // =========================================================

        public async Task<List<ResponsePaymentDTO>> GetAllByTenant(
            int tenantId,
            int userId,
            int year,
            int month,
            string? search = null)
        {
            await _permissionServices.CheckPermission(
                Permissions.PAYMENT_READ,
                tenantId
            );

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId,
                t => t.Professors,
                t => t.Students
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio."
                );
            }

            var isOwner = tenant.OwnerUserId == userId;
            var isProfessor = tenant.Professors.Any(p => p.UserId == userId);

            if (!isOwner && !isProfessor)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No tenés permisos para consultar los pagos de este negocio."
                );
            }

            var (startOfMonth, startOfNextMonth) =
                GetMonthRange(year, month);

            var payments = await GetPaymentRecordsAsync(
                p =>
                    p.TenantId == tenantId &&
                    p.PlanType == PlanType.STUDENT &&
                    p.PaymentDate >= startOfMonth &&
                    p.PaymentDate < startOfNextMonth,
                search,
                p => p.User,
                p => p.Student,
                p => p.Tenant
            );

            return await MapPaymentsWithPlanName(payments);
        }

        // =========================================================
        // PAGOS DE LOS TENANTS - SOLO ADMIN
        // =========================================================

        public async Task<List<ResponsePaymentDTO>> GetTenantPaymentsForAdmin(
            int userId,
            int year,
            int month,
            string? search = null)
        {
            var isAdmin =
                await _adminRepository.ExistsByUserId(userId);

            if (!isAdmin)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "Solo un administrador puede buscar los pagos de los negocios."
                );
            }

            var (startOfMonth, startOfNextMonth) =
                GetMonthRange(year, month);

            var payments = await GetPaymentRecordsAsync(
                p =>
                    p.PlanType == PlanType.TENANT &&
                    p.PaymentDate >= startOfMonth &&
                    p.PaymentDate < startOfNextMonth,
                search,
                p => p.User,
                p => p.Tenant
            );

            return await MapPaymentsWithPlanName(payments);
        }

        // =========================================================
        // CREAR PAGO MANUAL
        // =========================================================

        public async Task<ResponsePaymentDTO> CreateOne(
            CreatePaymentDTO createPaymentDTO)
        {
            if (createPaymentDTO.PlanType == PlanType.STUDENT)
            {
                await _permissionServices.CheckPermission(
                    Permissions.PAYMENT_CREATE
                );
            }
            else if (createPaymentDTO.PlanType == PlanType.TENANT)
            {
                var userId =
                    _httpContextAccessor.HttpContext?
                        .User.FindFirst("id")?.Value;

                if (!int.TryParse(userId, out var currentUserId))
                {
                    throw new HttpResponseError(
                        HttpStatusCode.Unauthorized,
                        "No se pudo identificar al usuario."
                    );
                }

                var isAdmin =
                    await _adminRepository.ExistsByUserId(
                        currentUserId
                    );

                if (!isAdmin)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.Forbidden,
                        "Solo un administrador puede registrar pagos de negocios."
                    );
                }
            }
            else
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Tipo de plan inválido."
                );
            }

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == createPaymentDTO.TenantId
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio."
                );
            }

            // =====================================================
            // ALUMNO
            // =====================================================

            if (createPaymentDTO.PlanType == PlanType.STUDENT)
            {
                if (!createPaymentDTO.StudentId.HasValue)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "Debés seleccionar un alumno."
                    );
                }

                var student = await _studentRepository.GetOneAsync(
                    s =>
                        s.Id == createPaymentDTO.StudentId.Value &&
                        s.TenantId == createPaymentDTO.TenantId
                );

                if (student == null)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "El usuario seleccionado no es alumno de este negocio."
                    );
                }

                if (
                    createPaymentDTO.UserId.HasValue &&
                    createPaymentDTO.UserId.Value != student.UserId
                )
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "El usuario indicado no corresponde al alumno seleccionado."
                    );
                }

                if (student.StudentPlanId != createPaymentDTO.PlanId)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "El plan indicado no corresponde al plan actual del alumno."
                    );
                }

                var studentPlan =
                    await _studentPlanRepository.GetOneAsync(
                        p => p.Id == student.StudentPlanId
                    );

                if (studentPlan == null)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.NotFound,
                        $"No se encontró el plan de estudiante con el Id = '{student.StudentPlanId}'"
                    );
                }

                if (
                    student.MonthlyFeeStatus == MonthlyFeeStatus.PAID &&
                    student.PaymentDueDate != null &&
                    student.PaymentDueDate.Value > DateTime.UtcNow
                )
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "El alumno ya tiene la cuota pagada y vigente."
                    );
                }

                var amount = studentPlan.Price;

                if (amount <= 0)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "El monto del plan debe ser mayor a 0."
                    );
                }

                var paymentMethod =
                    createPaymentDTO.PaymentMethod;

                if (
                    paymentMethod != PaymentMethod.CASH &&
                    paymentMethod != PaymentMethod.DEBIT_CARD &&
                    paymentMethod != PaymentMethod.BANK_TRANSFER
                )
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        $"No existe el método de pago con el nombre = '{paymentMethod}'"
                    );
                }

                var paymentDate = DateTime.UtcNow;

                var startedNewCycle =
                    student.MonthlyFeeStatus ==
                    MonthlyFeeStatus.OVERDUE;

                ResponsePaymentDTO response = null!;

                await _tenantCapacityService.ExecuteWithTenantLockAsync(
                    createPaymentDTO.TenantId,
                    async () =>
                    {
                        await _tenantCapacityService
                            .EnsureStudentActivationCapacityAsync(
                                createPaymentDTO.TenantId,
                                student.Id
                            );

                        var pendingPayment =
                            await _paymentRepository.GetOneAsync(
                                p =>
                                    p.StudentId == student.Id &&
                                    p.TenantId == createPaymentDTO.TenantId &&
                                    p.PlanType == PlanType.STUDENT &&
                                    p.Status == PaymentStatus.PENDING
                            );

                        if (pendingPayment != null)
                        {
                            throw new HttpResponseError(
                                HttpStatusCode.BadRequest,
                                "El alumno ya tiene un pago pendiente."
                            );
                        }

                        var payment = new Payment
                        {
                            UserId = student.UserId,
                            StudentId = student.Id,
                            Student = student,
                            Tenant = tenant,
                            PlanId = createPaymentDTO.PlanId,
                            PlanType = PlanType.STUDENT,
                            TenantId = createPaymentDTO.TenantId,
                            Amount = amount,
                            PaymentMethod = paymentMethod,
                            PaymentDate = paymentDate,
                            Status = PaymentStatus.PAID,
                            ExternalPaymentId = null,
                            StartedNewCycle = startedNewCycle
                        };

                        await _paymentRepository.CreateOneAsync(
                            payment
                        );

                        student.MonthlyFeeStatus =
                            MonthlyFeeStatus.PAID;

                        student.MonthlyFeeStatusUpdatedAt =
                            paymentDate;

                        if (startedNewCycle)
                        {
                            student.PaymentDueDate =
                                paymentDate.AddDays(30);
                            student.AdditionalClasses = 0;
                        }

                        await _studentRepository.UpdateOneAsync(
                            student
                        );

                        response = _mapper.Map<ResponsePaymentDTO>(
                            payment
                        );

                        response.StudentId = student.Id;
                        response.StudentName = student.Name;
                        response.StudentSurname = student.Surname;
                    }
                );

                return response;
            }

            // =====================================================
            // TENANT
            // =====================================================

            if (!createPaymentDTO.UserId.HasValue)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Los pagos de negocios requieren un usuario asociado."
                );
            }

            var user = await _userRepository.GetOneAsync(
                u => u.Id == createPaymentDTO.UserId.Value
            );

            if (user == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró un usuario con el Id = '{createPaymentDTO.UserId}'"
                );
            }

            if (tenant.TenantPlanId != createPaymentDTO.PlanId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El plan indicado no corresponde al plan actual del negocio."
                );
            }

            var tenantPlan =
                await _tenantPlanRepository.GetOneAsync(
                    p => p.Id == createPaymentDTO.PlanId
                );

            if (tenantPlan == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró un plan de negocio con el Id = '{createPaymentDTO.PlanId}'"
                );
            }

            if (tenantPlan.Price <= 0)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El monto del plan debe ser mayor a 0."
                );
            }

            var pendingTenantPayment =
                await _paymentRepository.GetOneAsync(
                    p =>
                        p.UserId == createPaymentDTO.UserId &&
                        p.TenantId == createPaymentDTO.TenantId &&
                        p.PlanType == PlanType.TENANT &&
                        p.Status == PaymentStatus.PENDING
                );

            if (pendingTenantPayment != null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El negocio ya tiene un pago pendiente."
                );
            }

            var tenantPaymentMethod =
                createPaymentDTO.PaymentMethod;

            if (
                tenantPaymentMethod != PaymentMethod.CASH &&
                tenantPaymentMethod != PaymentMethod.DEBIT_CARD &&
                tenantPaymentMethod != PaymentMethod.BANK_TRANSFER
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    $"No existe el método de pago con el nombre = '{tenantPaymentMethod}'"
                );
            }

            var tenantPaymentDate = DateTime.UtcNow;

            var tenantStartedNewCycle =
                !await _tenantSubscriptionService.HasCurrentSubscriptionAsync(
                    tenant.Id
                );

            var tenantPayment = new Payment
            {
                UserId = createPaymentDTO.UserId,
                Tenant = tenant,
                PlanId = createPaymentDTO.PlanId,
                PlanType = PlanType.TENANT,
                TenantId = createPaymentDTO.TenantId,
                Amount = tenantPlan.Price,
                PaymentMethod = tenantPaymentMethod,
                PaymentDate = tenantPaymentDate,
                Status = PaymentStatus.PAID,
                ExternalPaymentId = null,
                StartedNewCycle = tenantStartedNewCycle
            };

            _db.Payments.Add(tenantPayment);
            await _tenantSubscriptionService.RecalculateAsync(tenant.Id);

            return _mapper.Map<ResponsePaymentDTO>(
                tenantPayment
            );
        }

        // =========================================================
        // MIS PAGOS EN UN TENANT
        // =========================================================

        public async Task<List<ResponsePaymentDTO>> GetMyPaymentsByTenant(
            int userId,
            int tenantId,
            int year,
            int month,
            string? search = null)
        {
            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio."
                );
            }

            var student = await _studentRepository.GetOneAsync(
                s =>
                    s.UserId == userId &&
                    s.TenantId == tenantId
            );

            if (student == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No pertenecés a este negocio."
                );
            }

            var (startOfMonth, startOfNextMonth) =
                GetMonthRange(year, month);

            var payments = await GetPaymentRecordsAsync(
                p =>
                    p.UserId == userId &&
                    p.TenantId == tenantId &&
                    p.PlanType == PlanType.STUDENT &&
                    p.PaymentDate >= startOfMonth &&
                    p.PaymentDate < startOfNextMonth,
                search,
                p => p.User,
                p => p.Student,
                p => p.Tenant
            );

            return await MapPaymentsWithPlanName(
                payments
            );
        }

        // =========================================================
        // ESTADO DE MI CUOTA
        // =========================================================

        public async Task<MyTenantPaymentStatusDTO> GetMyTenantPaymentStatus(
            int userId,
            int tenantId)
        {
            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio."
                );
            }

            var student = await _studentRepository.GetOneAsync(
                s =>
                    s.UserId == userId &&
                    s.TenantId == tenantId
            );

            if (student == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No pertenecés a este negocio."
                );
            }

            var plan = await _studentPlanRepository.GetOneAsync(
                p => p.Id == student.StudentPlanId
            );

            if (plan == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el plan del alumno."
                );
            }

            return new MyTenantPaymentStatusDTO
            {
                TenantId = tenant.Id,
                TenantName = tenant.Name,

                PlanName = plan.Name,
                PlanPrice = plan.Price,

                MonthlyFeeStatus =
                    student.MonthlyFeeStatus,

                MonthlyFeeStatusUpdatedAt =
                    student.MonthlyFeeStatusUpdatedAt,

                MercadoPagoConnected =
                    !string.IsNullOrWhiteSpace(
                        tenant.MercadoPagoAccessToken
                    )
            };
        }

        // =========================================================
        // CREAR PAGO MERCADO PAGO - ALUMNO
        // =========================================================

        public async Task<string> CreateMercadoPagoStudentPayment(
            int userId,
            int tenantId)
        {
            var user = await _userRepository.GetOneAsync(
                u => u.Id == userId
            );

            if (user == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el usuario."
                );
            }

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio."
                );
            }

            var student = await _studentRepository.GetOneAsync(
                s =>
                    s.UserId == userId &&
                    s.TenantId == tenantId
            );

            if (student == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No pertenecés a este negocio."
                );
            }

            var studentPlan =
                await _studentPlanRepository.GetOneAsync(
                    p => p.Id == student.StudentPlanId
                );

            if (studentPlan == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el plan del alumno."
                );
            }

            if (studentPlan.Price <= 0)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El monto del plan debe ser mayor a 0."
                );
            }

            if (string.IsNullOrWhiteSpace(
                tenant.MercadoPagoAccessToken))
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Este negocio no tiene Mercado Pago conectado."
                );
            }

            if (
                student.MonthlyFeeStatus == MonthlyFeeStatus.PAID &&
                student.PaymentDueDate != null &&
                student.PaymentDueDate.Value > DateTime.UtcNow
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Ya realizaste el pago y tu cuota todavía está vigente."
                );
            }

            var existingPayment =
                await _paymentRepository.GetOneAsync(
                    p =>
                        (
                            p.StudentId == student.Id ||
                            (
                                p.StudentId == null &&
                                p.UserId == userId
                            )
                        ) &&
                        p.TenantId == tenantId &&
                        p.PlanType == PlanType.STUDENT &&
                        p.Status == PaymentStatus.PENDING
                );

            if (existingPayment != null)
            {
                return await _mercadoPagoServices.CreatePreference(
                    tenant,
                    existingPayment,
                    user,
                    studentPlan.Name
                );
            }

            var payment = new Payment
            {
                UserId = userId,
                StudentId = student.Id,
                Student = student,
                PlanId = studentPlan.Id,
                PlanType = PlanType.STUDENT,
                TenantId = tenantId,
                Amount = studentPlan.Price,
                PaymentMethod = PaymentMethod.MERCADO_PAGO,
                PaymentDate = DateTime.UtcNow,
                Status = PaymentStatus.PENDING,
                ExternalPaymentId = null,
                StartedNewCycle = false
            };

            await _paymentRepository.CreateOneAsync(
                payment
            );

            return await _mercadoPagoServices.CreatePreference(
                tenant,
                payment,
                user,
                studentPlan.Name
            );
        }

        // =========================================================
        // ELIMINAR
        // =========================================================

        public async Task DeleteOne(int id)
        {
            var payment = await _paymentRepository.GetOneAsync(
                p => p.Id == id,
                p => p.User,
                p => p.Student,
                p => p.Tenant
            );

            if (payment == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró un pago con el Id = '{id}'"
                );
            }

            if (payment.PlanType == PlanType.TENANT)
            {
                await _permissionServices.CheckAdminPermission(
                    Permissions.ADMIN_PAYMENTS
                );
            }
            else if (payment.PlanType == PlanType.STUDENT)
            {
                await _permissionServices.CheckPermission(
                    Permissions.PAYMENT_DELETE,
                    payment.TenantId
                );
            }

            // =====================================================
            // PAGO DE ALUMNO
            // =====================================================

            if (
                payment.PlanType == PlanType.STUDENT &&
                payment.Status == PaymentStatus.PAID
            )
            {
                var student = await GetStudentForPayment(payment);

                if (student == null)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.NotFound,
                        "No se encontró el alumno asociado al pago."
                    );
                }

                var lastPaidPayment =
                    await _paymentRepository.Query()
                        .Where(
                            p =>
                                p.TenantId == payment.TenantId &&
                                p.PlanType == PlanType.STUDENT &&
                                p.Status == PaymentStatus.PAID &&
                                (
                                    p.StudentId == student.Id ||
                                    (
                                        p.StudentId == null &&
                                        p.UserId == payment.UserId
                                    )
                                )
                        )
                        .OrderByDescending(p => p.PaymentDate)
                        .FirstOrDefaultAsync();

                if (
                    lastPaidPayment == null ||
                    lastPaidPayment.Id != payment.Id
                )
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        "Solo se puede eliminar el último pago del alumno."
                    );
                }

                if (payment.StartedNewCycle)
                {
                    student.MonthlyFeeStatus =
                        MonthlyFeeStatus.OVERDUE;

                    student.MonthlyFeeStatusUpdatedAt =
                        DateTime.UtcNow;

                    student.PaymentDueDate = null;
                    student.AdditionalClasses = 0;
                }
                else
                {
                    student.MonthlyFeeStatus =
                        MonthlyFeeStatus.PENDING;
                }

                await _studentRepository.UpdateOneAsync(
                    student
                );
            }

            // =====================================================
            // PAGO DE TENANT
            // =====================================================

            if (
                payment.PlanType == PlanType.TENANT &&
                payment.Status == PaymentStatus.PAID
            )
            {
                var tenant =
                    await _tenantRepository.GetOneAsync(
                        t => t.Id == payment.TenantId
                    );

                if (tenant == null)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.NotFound,
                        "No se encontró el negocio asociado al pago."
                    );
                }

            }

            if (payment.PlanType == PlanType.TENANT)
            {
                _db.Payments.Remove(payment);
                await _tenantSubscriptionService.RecalculateAsync(
                    payment.TenantId,
                    removedPaidPayment:
                        payment.Status == PaymentStatus.PAID
                );
                return;
            }

            await _paymentRepository.DeleteOneAsync(
                payment
            );
        }

        // =========================================================
        // ACTUALIZAR
        // =========================================================

        public async Task<ResponsePaymentDTO> UpdateOne(
            int id,
            UpdatePaymentDTO updatePaymentDTO)
        {
            var payment = await _paymentRepository.GetOneAsync(
                p => p.Id == id,
                p => p.User,
                p => p.Student,
                p => p.Tenant
            );

            if (payment == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró un pago con el Id = '{id}'"
                );
            }

            if (payment.PlanType == PlanType.TENANT)
            {
                await _permissionServices.CheckAdminPermission(
                    Permissions.ADMIN_PAYMENTS
                );
            }
            else if (payment.PlanType == PlanType.STUDENT)
            {
                await _permissionServices.CheckPermission(
                    Permissions.PAYMENT_UPDATE,
                    payment.TenantId
                );
            }

            if (updatePaymentDTO.PaymentMethod != null)
            {
                var paymentMethod =
                    updatePaymentDTO.PaymentMethod;

                if (
                    paymentMethod != PaymentMethod.CASH &&
                    paymentMethod != PaymentMethod.DEBIT_CARD &&
                    paymentMethod != PaymentMethod.BANK_TRANSFER &&
                    paymentMethod != PaymentMethod.MERCADO_PAGO
                )
                {
                    throw new HttpResponseError(
                        HttpStatusCode.BadRequest,
                        $"No existe el método de pago con el nombre = '{paymentMethod}'"
                    );
                }

                payment.PaymentMethod = paymentMethod;
            }

            await _paymentRepository.UpdateOneAsync(
                payment
            );

            return _mapper.Map<ResponsePaymentDTO>(
                payment
            );
        }

        // =========================================================
        // WEBHOOK MERCADO PAGO
        // =========================================================

        public async Task ProcessMercadoPagoWebhook(
            MercadoPagoWebhookDTO webhook,
            string correlationId)
        {
            if (webhook.Type != "payment")
            {
                return;
            }

            if (
                webhook.Data == null ||
                string.IsNullOrWhiteSpace(webhook.Data.Id)
            )
            {
                return;
            }

            if (!webhook.UserId.HasValue || webhook.UserId.Value <= 0)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "La notificación de Mercado Pago no contiene un identificador de cuenta receptora válido."
                );
            }

            var mercadoPagoPaymentId =
                webhook.Data.Id;
            var receiverAccountId = webhook.UserId.Value;

            var linkedTenants = await _tenantRepository.GetAllAsync(
                tenant =>
                    tenant.MercadoPagoUserId ==
                    receiverAccountId.ToString()
            );

            if (linkedTenants.Count == 0)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el tenant asociado a la cuenta de Mercado Pago."
                );
            }

            MercadoPagoPaymentResponseDTO? mercadoPagoPayment = null;
            Exception? lastPaymentQueryException = null;

            foreach (var credentialTenant in linkedTenants)
            {
                try
                {
                    mercadoPagoPayment =
                        await _mercadoPagoServices.GetPayment(
                            credentialTenant,
                            mercadoPagoPaymentId,
                            correlationId
                        );
                    break;
                }
                catch (Exception ex)
                {
                    lastPaymentQueryException = ex;
                }
            }

            if (mercadoPagoPayment == null)
            {
                throw new InvalidOperationException(
                    "No se pudo consultar el pago de Mercado Pago usando las credenciales de los negocios vinculados.",
                    lastPaymentQueryException);
            }

            if (!string.Equals(
                mercadoPagoPayment.Id.ToString(),
                mercadoPagoPaymentId,
                StringComparison.Ordinal))
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El identificador del pago consultado no coincide con el de la notificación."
                );
            }

            if (string.IsNullOrWhiteSpace(
                mercadoPagoPayment.ExternalReference))
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El pago de Mercado Pago no tiene external_reference."
                );
            }

            if (!int.TryParse(
                mercadoPagoPayment.ExternalReference,
                out var paymentId))
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El external_reference del pago no es válido."
                );
            }

            var payment =
                await _paymentRepository.GetOneAsync(
                    p => p.Id == paymentId
                );

            if (payment == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    $"No se encontró el pago de TurnoFacil con el Id = '{paymentId}'."
                );
            }

            var paymentTenant = await _tenantRepository.GetOneAsync(
                tenant => tenant.Id == payment.TenantId
            );

            if (paymentTenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio asociado al pago local."
                );
            }

            var receiverAccountIdString = receiverAccountId.ToString();

            if (paymentTenant.MercadoPagoUserId != receiverAccountIdString)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "La cuenta de Mercado Pago de la notificación no coincide con la cuenta vinculada al negocio del pago."
                );
            }

            if (mercadoPagoPayment.CollectorId != receiverAccountId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "La cuenta receptora informada por Mercado Pago no coincide con el collector_id del pago."
                );
            }

            if (
                payment.Amount !=
                mercadoPagoPayment.TransactionAmount
            )
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El monto del pago no coincide con el monto registrado."
                );
            }

            if (mercadoPagoPayment.CurrencyId != "ARS")
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "La moneda del pago no es válida."
                );
            }

            var incomingMercadoPagoPaymentId =
                mercadoPagoPayment.Id.ToString();

            if (payment.Status == PaymentStatus.PAID)
            {
                if (payment.ExternalPaymentId != incomingMercadoPagoPaymentId)
                {
                    throw new HttpResponseError(
                        HttpStatusCode.Conflict,
                        "El pago local ya fue completado con otro pago de Mercado Pago."
                    );
                }

                return;
            }

            if (!string.IsNullOrWhiteSpace(payment.ExternalPaymentId) &&
                payment.ExternalPaymentId != incomingMercadoPagoPaymentId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Conflict,
                    "El pago local ya está asociado a otro pago de Mercado Pago."
                );
            }

            payment.ExternalPaymentId =
                incomingMercadoPagoPaymentId;
            var approvalDate = DateTime.UtcNow;
            var paymentWasPersisted = false;

            switch (mercadoPagoPayment.Status)
            {
                case "approved":
                    if (payment.PlanType == PlanType.STUDENT)
                    {
                        await _tenantCapacityService
                            .ExecuteWithTenantLockAsync(
                                payment.TenantId,
                                async () =>
                                {
                                    var student =
                                        await GetStudentForPayment(payment);

                                    if (student != null)
                                    {
                                        await _tenantCapacityService
                                            .EnsureStudentActivationCapacityAsync(
                                                payment.TenantId,
                                                student.Id
                                            );
                                    }

                                    if (payment.Status != PaymentStatus.PAID)
                                    {
                                        payment.PaymentDate = approvalDate;
                                    }

                                    payment.Status =
                                        PaymentStatus.PAID;

                                    if (student != null)
                                    {
                                        var startedNewCycle =
                                            student.MonthlyFeeStatus ==
                                            MonthlyFeeStatus.OVERDUE;

                                        payment.StartedNewCycle =
                                            startedNewCycle;

                                        student.MonthlyFeeStatus =
                                            MonthlyFeeStatus.PAID;

                                        student.MonthlyFeeStatusUpdatedAt =
                                            approvalDate;

                                        if (startedNewCycle)
                                        {
                                            student.PaymentDueDate =
                                                approvalDate.AddDays(30);
                                            student.AdditionalClasses = 0;
                                        }

                                        await _studentRepository.UpdateOneAsync(
                                            student
                                        );
                                    }

                                    await _paymentRepository.UpdateOneAsync(
                                        payment
                                    );

                                    paymentWasPersisted = true;
                                }
                            );
                    }
                    else
                    {
                        if (payment.Status != PaymentStatus.PAID)
                        {
                            payment.PaymentDate = approvalDate;
                        }

                        payment.Status =
                            PaymentStatus.PAID;
                    }

                    break;

                case "rejected":

                    payment.Status =
                        PaymentStatus.REJECTED;

                    break;

                case "cancelled":

                    payment.Status =
                        PaymentStatus.CANCELLED;

                    break;

                case "pending":
                case "in_process":

                    payment.Status =
                        PaymentStatus.PENDING;

                    break;
            }

            if (payment.PlanType == PlanType.TENANT)
            {
                await _tenantSubscriptionService.RecalculateAsync(
                    payment.TenantId
                );
            }
            else if (!paymentWasPersisted)
            {
                await _paymentRepository.UpdateOneAsync(payment);
            }
        }

        // =========================================================
        // OBTENER UN PAGO
        // =========================================================

        public async Task<ResponsePaymentDTO> GetOne(
            int paymentId,
            int userId)
        {
            var payment = await _paymentRepository.GetOneAsync(
                p => p.Id == paymentId,
                p => p.User,
                p => p.Student,
                p => p.Tenant
            );

            if (payment == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el pago."
                );
            }

            if (payment.UserId != userId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No tenés permisos para consultar este pago."
                );
            }

            var result =
                _mapper.Map<ResponsePaymentDTO>(
                    payment
                );

            if (payment.PlanType == PlanType.STUDENT)
            {
                var plan =
                    await _studentPlanRepository.GetOneAsync(
                        p => p.Id == payment.PlanId
                    );

                if (plan != null)
                {
                    result.PlanName = plan.Name;
                }
            }
            else if (payment.PlanType == PlanType.TENANT)
            {
                var plan =
                    await _tenantPlanRepository.GetOneAsync(
                        p => p.Id == payment.PlanId
                    );

                if (plan != null)
                {
                    result.PlanName = plan.Name;
                }
            }

            return result;
        }

        // =========================================================
        // PAGOS DE MIS NEGOCIOS
        // =========================================================

        public async Task<List<ResponseMyBusinessPaymentDTO>> GetMyBusinessPayments(
            int userId,
            int year,
            int month)
        {
            var tenants =
                await _tenantRepository.GetMyOwnedTenants(
                    userId
                );

            var (startOfMonth, startOfNextMonth) =
                GetMonthRange(year, month);

            var result =
                new List<ResponseMyBusinessPaymentDTO>();

            foreach (var tenant in tenants)
            {
                var plan =
                    await _tenantPlanRepository.GetOneAsync(
                        p => p.Id == tenant.TenantPlanId
                    );

                if (plan == null)
                {
                    continue;
                }

                var payment =
                    await _paymentRepository.GetOneAsync(
                        p =>
                            p.UserId == userId &&
                            p.TenantId == tenant.Id &&
                            p.PlanType == PlanType.TENANT &&
                            p.Status == PaymentStatus.PAID &&
                            p.PaymentDate >= startOfMonth &&
                            p.PaymentDate < startOfNextMonth
                    );

                result.Add(
                    new ResponseMyBusinessPaymentDTO
                    {
                        TenantId = tenant.Id,
                        TenantName = tenant.Name,

                        PlanName = plan.Name,
                        PlanPrice = plan.Price,

                        MonthlyFeeStatus =
                            tenant.MonthlyFeeStatus,

                        MonthlyFeeStatusUpdatedAt =
                            tenant.MonthlyFeeStatusUpdatedAt,

                        MercadoPagoConnected =
                            !string.IsNullOrWhiteSpace(
                                tenant.MercadoPagoAccessToken
                            )
                    }
                );
            }

            return result;
        }

        // =========================================================
        // CREAR PAGO MERCADO PAGO - TENANT
        // =========================================================

        public async Task<string> CreateMercadoPagoTenantPayment(
            int userId,
            int tenantId)
        {
            var user = await _userRepository.GetOneAsync(
                u => u.Id == userId
            );

            if (user == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el usuario."
                );
            }

            var tenant = await _tenantRepository.GetOneAsync(
                t => t.Id == tenantId
            );

            if (tenant == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el negocio."
                );
            }

            if (tenant.OwnerUserId != userId)
            {
                throw new HttpResponseError(
                    HttpStatusCode.Forbidden,
                    "No sos el dueño de este negocio."
                );
            }

            var tenantPlan =
                await _tenantPlanRepository.GetOneAsync(
                    p => p.Id == tenant.TenantPlanId
                );

            if (tenantPlan == null)
            {
                throw new HttpResponseError(
                    HttpStatusCode.NotFound,
                    "No se encontró el plan del negocio."
                );
            }

            if (tenantPlan.Price <= 0)
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "El monto del plan debe ser mayor a 0."
                );
            }

            if (string.IsNullOrWhiteSpace(
                tenant.MercadoPagoAccessToken))
            {
                throw new HttpResponseError(
                    HttpStatusCode.BadRequest,
                    "Este negocio no tiene Mercado Pago conectado."
                );
            }

            var existingPayment =
                await _paymentRepository.GetOneAsync(
                    p =>
                        p.UserId == userId &&
                        p.TenantId == tenantId &&
                        p.PlanType == PlanType.TENANT &&
                        p.Status == PaymentStatus.PENDING
                );

            if (existingPayment != null)
            {
                return await _mercadoPagoServices.CreatePreference(
                    tenant,
                    existingPayment,
                    user,
                    tenantPlan.Name
                );
            }

            var payment = new Payment
            {
                UserId = userId,
                PlanId = tenantPlan.Id,
                PlanType = PlanType.TENANT,
                TenantId = tenantId,
                Amount = tenantPlan.Price,
                PaymentMethod = PaymentMethod.MERCADO_PAGO,
                PaymentDate = DateTime.UtcNow,
                Status = PaymentStatus.PENDING,
                ExternalPaymentId = null,
                StartedNewCycle = false
            };

            await _paymentRepository.CreateOneAsync(
                payment
            );

            return await _mercadoPagoServices.CreatePreference(
                tenant,
                payment,
                user,
                tenantPlan.Name
            );
        }
    }
}