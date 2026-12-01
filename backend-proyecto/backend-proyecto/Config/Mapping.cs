using AutoMapper;
using backend_proyecto.Enums;
using backend_proyecto.Models;
using backend_proyecto.Models.DTOs;

namespace backend_proyecto.Config
{
    public class Mapping : Profile
    {
        public Mapping()
        {
            //// Defaults
            //CreateMap<int?, int>().ConvertUsing((src, dest) => src ?? dest);
            //CreateMap<bool?, bool>().ConvertUsing((src, dest) => src ?? dest);
            //CreateMap<string?, string>().ConvertUsing((src, dest) => src ?? dest);
            //CreateMap<decimal?, decimal>().ConvertUsing((src, dest) => src ?? dest);
            //CreateMap<DateTime?, DateTime>().ConvertUsing((src, dest) => src ?? dest);
            //CreateMap<TimeOnly?, TimeOnly>().ConvertUsing((src, dest) => src ?? dest);

            // user
            CreateMap<User, UserWithoutPassDTO>();
            CreateMap<RegisterDTO, User>();
            CreateMap<UpdateUserDTO, User>()
                .ForMember(d => d.Name,
                    o => o.Condition(s => s.Name != null))
                .ForMember(d => d.Surname,
                    o => o.Condition(s => s.Surname != null))
                .ForMember(d => d.PhoneNumber,
                    o => o.Condition(s => s.PhoneNumber != null));

            // tenantPlan
            CreateMap<CreateTenantPlanDTO, TenantPlan>();
            CreateMap<UpdateTenantPlanDTO, TenantPlan>()
                .ForAllMembers(opts =>
                    opts.Condition((src, dest, srcMember) => srcMember != null)
                );
            CreateMap<TenantPlan, ResponseTenantPlanDTO>();

            // studentPlan
            CreateMap<CreateStudentPlanDTO, StudentPlan>();
            CreateMap<UpdateStudentPlanDTO, StudentPlan>();
            CreateMap<StudentPlan, ResponseStudentPlanDTO>();

            // student
            CreateMap<AssignStudentDTO, Student>();
            CreateMap<CreateStudentDTO, Student>();
            CreateMap<Student, ResponseStudentDTO>();
            CreateMap<UpdateStudentDTO, Student>();

            // professor
            CreateMap<AssignProfessorDTO, Professor>();
            CreateMap<Professor, ResponseProfessorDTO>()
                .ForMember(dest => dest.Specialities, opt => opt.MapFrom(src => src.ProfessorSpecialities));

            // speciality
            CreateMap<CreateSpecialityDTO, Speciality>();
            CreateMap<UpdateSpecialityDTO, Speciality>();
            CreateMap<Speciality, ResponseSpecialityDTO>();

            // activity
            CreateMap<CreateActivityDTO, Activity>();
            CreateMap<UpdateActivityDTO, Activity>();
            CreateMap<Activity, ResponseActivityDTO>();

            // payment
            CreateMap<CreatePaymentDTO, Payment>();
            CreateMap<UpdatePaymentDTO, Payment>()
            .ForAllMembers(opts =>
                opts.Condition((src, dest, srcMember) => srcMember != null)
            );
            CreateMap<Payment, ResponsePaymentDTO>()
                .ForMember(dest => dest.TenantName,
                    opt => opt.MapFrom(src => src.Tenant != null ? src.Tenant.Name : string.Empty))
                .ForMember(dest => dest.StudentName,
                    opt => opt.MapFrom(src => src.Student != null ? src.Student.Name : null))
                .ForMember(dest => dest.StudentSurname,
                    opt => opt.MapFrom(src => src.Student != null ? src.Student.Surname : null));

            // class
            CreateMap<CreateClassDTO, Class>();
            CreateMap<UpdateClassDTO, Class>();
            CreateMap<Class, ResponseClassDTO>()
                .ForMember(dest => dest.ReservationsCount,
                    opt => opt.MapFrom(src => src.Reservations.Count()))
                .ForMember(dest => dest.AvailableSpots,
                    opt => opt.MapFrom(src => src.MaxCapacity - src.Reservations.Count()))
                .ForMember(dest => dest.HasStudentOriginReservation,
                    opt => opt.MapFrom(src => src.Reservations.Any(
                        reservation =>
                            reservation.ReservationOrigin ==
                            ReservationOrigin.Student
                    )));

            CreateMap<Reservation, ResponseClassStudentDTO>()
                .ForMember(d => d.ReservationId,
                    o => o.MapFrom(s => s.Id))
                .ForMember(d => d.StudentId,
                    o => o.MapFrom(s => s.Student.Id))
                .ForMember(d => d.Name,
                    o => o.MapFrom(s => s.Student.Name))
                .ForMember(d => d.Surname,
                    o => o.MapFrom(s => s.Student.Surname))
                .ForMember(d => d.Email,
                    o => o.MapFrom(s => s.Student.User != null ? s.Student.User.Email : string.Empty))
                .ForMember(d => d.ReservationStatus,
                    o => o.MapFrom(s => s.ReservationStatus))
                .ForMember(d => d.ReservationOrigin,
                    o => o.MapFrom(s => s.ReservationOrigin));

            // reservation
            CreateMap<Reservation, ResponseReservationDTO>()
                .ForMember(d => d.ReservationOrigin,
                    o => o.MapFrom(s => s.ReservationOrigin));

            // tenant
            CreateMap<Tenant, ResponseTenantDTO>();
            CreateMap<UpdateTenantDTO, Tenant>();

            // professorSpeciality
            CreateMap<ProfessorSpeciality, ResponseProfessorSpecialityDTO>()
                .ForMember(dest => dest.SpecialityId, opt => opt.MapFrom(src => src.SpecialityId))
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Speciality.Name));

            // waitlist
            CreateMap<Waitlist, ResponseWaitlistDTO>();

            // news
            CreateMap<CreateNewsDTO, News>();
            CreateMap<UpdateNewsDTO, News>();
            CreateMap<News, ResponseNewsDTO>();

            // exersice
            CreateMap<CreateExerciseDTO, Exercise>();
            CreateMap<UpdateExerciseDTO, Exercise>();
            CreateMap<Exercise, ResponseExerciseDTO>();

            // routine
            CreateMap<CreateRoutineDTO, Routine>()
                .ForMember(
                    dest => dest.RoutineExercises,
                    opt => opt.Ignore()
                );
            CreateMap<UpdateRoutineDTO, Routine>()
                .ForMember(
                    dest => dest.RoutineExercises,
                    opt => opt.Ignore()
                );
            CreateMap<Routine, ResponseRoutineDTO>()
                .ForMember(
                    dest => dest.Exercises,
                    opt => opt.MapFrom(src => src.RoutineExercises)
                );

            // routine exercise
            CreateMap<RoutineExercise, ResponseRoutineExerciseDTO>();

            // class template
            CreateMap<CreateClassTemplateDTO, ClassTemplate>();
            CreateMap<UpdateClassTemplateDTO, ClassTemplate>();

            CreateMap<ClassTemplate, ResponseClassTemplateDTO>()
                .ForMember(dest => dest.ActivityName,
                    opt => opt.MapFrom(src => src.Activity.Name))
                .ForMember(dest => dest.ProfessorName,
                    opt => opt.MapFrom(src => src.Professor.User.Name))
                .ForMember(dest => dest.ProfessorSurname,
                    opt => opt.MapFrom(src => src.Professor.User.Surname));

            CreateMap<ClassTemplateStudent, ResponseClassTemplateStudentDTO>()
                .ForMember(dest => dest.StudentName,
                    opt => opt.MapFrom(src => src.Student.Name))
                .ForMember(dest => dest.StudentSurname,
                    opt => opt.MapFrom(src => src.Student.Surname));
            CreateMap<ClassTemplate, Class>()
                .ForMember(
                    dest => dest.Id,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.Date,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.Activity,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.Professor,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.Tenant,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.Reservations,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.Waitlists,
                    opt => opt.Ignore()
                )
                .ForMember(
                    dest => dest.ActivityName,
                    opt => opt.MapFrom(
                        src => src.Activity.Name
                    )
                );
        }
    }
}
