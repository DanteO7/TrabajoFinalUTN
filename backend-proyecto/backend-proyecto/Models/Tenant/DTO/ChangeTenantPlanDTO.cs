using System.ComponentModel.DataAnnotations;

namespace backend_proyecto.Models.DTOs
{
    public class ChangeTenantPlanDTO
    {
        [Range(1, int.MaxValue)]
        public int TenantPlanId { get; set; }
    }
}
