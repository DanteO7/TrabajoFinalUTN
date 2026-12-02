import { Check } from "lucide-react";
import { useTranslation } from "react-i18next";
import { formatNumber } from "../../utils/formatting";
import { useTenantStore } from "../../store/tenant-store";

export default function ClassCard({
  classItem,
  tenantId,
  isSelected,
  canSelect,
  onToggleSelection,
  onPointerDown,
  onPointerMove,
  onPointerUp,
  onPointerCancel,
  onClickCapture,
  onContextMenu,
  onClick,
}) {
  const { t } = useTranslation();
  const roles = useTenantStore(
    (state) => state.userPermissionsInTenant[tenantId]?.roles,
  );
  const canViewStudentOriginIndicator =
    roles?.includes("Tenant") || roles?.includes("Professor");
  const showStudentEnrollmentIndicator =
    !canViewStudentOriginIndicator &&
    roles?.includes("Student") &&
    classItem.isCurrentStudentEnrolled;
  const showStudentOriginIndicator =
    canViewStudentOriginIndicator && classItem.hasStudentOriginReservation;
  const isFull =
    classItem.reservationsCount != null &&
    classItem.reservationsCount === classItem.maxCapacity;

  const studentsCount =
    classItem.reservationsCount ?? classItem.students?.length ?? 0;

  return (
    <div
      onPointerDown={onPointerDown}
      onPointerMove={onPointerMove}
      onPointerUp={onPointerUp}
      onPointerCancel={onPointerCancel}
      onClickCapture={onClickCapture}
      onContextMenu={onContextMenu}
      onClick={onClick}
      className={`relative cursor-pointer rounded-lg border p-5 shadow-md transition-[background-color,border-color,box-shadow,transform] duration-300 ${
        isSelected
          ? "border-[#FC697B] bg-red-100"
          : isFull
            ? "border-gray-400 bg-red-100"
            : "border-gray-400 bg-[#F1EEF3] hover:bg-[#EFECF0]"
      }`}
    >
      {(showStudentOriginIndicator || showStudentEnrollmentIndicator) && (
        <span
          title={t(
            showStudentEnrollmentIndicator
              ? "classCard.currentStudentEnrolledTooltip"
              : "classCard.hasStudentReservationsTooltip",
          )}
          aria-label={t(
            showStudentEnrollmentIndicator
              ? "classCard.currentStudentEnrolledTooltip"
              : "classCard.hasStudentReservationsTooltip",
          )}
          role="img"
          className={`absolute top-2 right-2 z-10 h-2 w-2 rounded-full ring-2 ${
            showStudentEnrollmentIndicator
              ? "bg-green-500 ring-green-300"
              : "bg-blue-500 ring-blue-300"
          }`}
        />
      )}
      <div className="grid grid-cols-2 items-center">
        <div className="flex items-center gap-5">
          {canSelect && (
            <button
              type="button"
              aria-label={
                isSelected ? t("classCard.deselect") : t("classCard.select")
              }
              onClick={(event) => {
                event.stopPropagation();

                if (canSelect) {
                  onToggleSelection?.();
                }
              }}
              className={`hidden h-7 w-7 shrink-0 cursor-pointer items-center justify-center rounded border transition-[background-color,border-color] duration-200 min-[900px]:flex ${
                isSelected
                  ? "border-[#FC697B] bg-red-100 hover:border-[#e93146]"
                  : "border-gray-400 hover:border-gray-500"
              }`}
            >
              {isSelected && (
                <span className="text-xl text-[#FC697B]">
                  <Check />
                </span>
              )}
            </button>
          )}

          <div className="min-w-0">
            <h3 className="mb-1 text-xl font-semibold">
              {classItem.activityName}
            </h3>

            <p className="text-gray-500">
              {classItem.professor?.user?.name ?? classItem.professorName}{" "}
              {classItem.professor?.user?.surname ?? classItem.professorSurname}
            </p>
          </div>
        </div>

        <div className="text-right">
          <p className="font-semibold">
            {classItem.startTime.slice(0, 5)} - {classItem.endTime.slice(0, 5)}
          </p>

          <p className="mt-1 text-gray-500">
            {t("classModal.availabilityCount", {
              count: formatNumber(studentsCount),
              capacity: formatNumber(classItem.maxCapacity),
            })}
          </p>
        </div>
      </div>
    </div>
  );
}
