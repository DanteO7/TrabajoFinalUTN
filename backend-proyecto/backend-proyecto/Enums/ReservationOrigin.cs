using backend_proyecto.Utils.Errors;
using System.Net;

namespace backend_proyecto.Enums
{
    public enum ReservationOrigin
    {
        Unknown = 0,
        Student = 1,
        Professor = 2,
        Tenant = 3
    }

    public static class ReservationOriginResolver
    {
        public static ReservationOrigin Resolve(
            int userId,
            int tenantOwnerUserId,
            bool isProfessor,
            int? studentUserId)
        {
            if (userId == tenantOwnerUserId)
            {
                return ReservationOrigin.Tenant;
            }

            if (isProfessor)
            {
                return ReservationOrigin.Professor;
            }

            if (studentUserId == userId)
            {
                return ReservationOrigin.Student;
            }

            throw new HttpResponseError(
                HttpStatusCode.Forbidden,
                "No tenés permiso para crear esta reserva"
            );
        }
    }
}
