import { Info, Trash2, UserCheck, UserX } from "lucide-react";
import { useTranslation } from "react-i18next";

export default function ClassStudentCard({
  student,
  onDelete,
  onMarkAbsent,
  onMarkPresent,
  isPending,
  classStarted = false,
  canMarkAbsent = false,
  isAbsent = false,
  isTemplate = false,
}) {
  const { t } = useTranslation();
  const isStudentOrigin =
    !isTemplate && Number(student.reservationOrigin) === 1;
  const originLabel = isTemplate
    ? null
    : t(
        {
          0: "classStudentsModal.originUnknown",
          1: "classStudentsModal.originStudent",
          2: "classStudentsModal.originProfessor",
          3: "classStudentsModal.originTenant",
        }[Number(student.reservationOrigin)] ||
          "classStudentsModal.originUnknown",
      );

  return (
    <div
      className={`flex items-center justify-between rounded-lg border p-4 ${
        isAbsent
          ? "bg-red-50 border-red-400"
          : isStudentOrigin
          ? "bg-blue-50 border-blue-400"
          : "bg-[#f4f0f5] border-gray-400"
      }`}
    >
      <div>
        <p className="font-semibold text-[#333]">
          {isTemplate
            ? `${student.studentName} ${student.studentSurname}`
            : `${student.name} ${student.surname}`}
        </p>

        {!isTemplate && (
          <p className="text-[13px] text-gray-500">{student.email}</p>
        )}
        {isAbsent && (
          <p className="mt-1 text-sm font-semibold text-red-700">
            {t("classStudentsModal.absent")}
          </p>
        )}
      </div>

      <div className="flex items-center gap-3">
        {!isTemplate && (
          <span
            title={originLabel}
            aria-label={originLabel}
            role="img"
            className="text-gray-500 hidden min-[420px]:flex"
          >
            <Info size={16} />
          </span>
        )}
        {!isTemplate && classStarted ? (
          canMarkAbsent && (
            <button
              onClick={isAbsent ? onMarkPresent : onMarkAbsent}
              disabled={isPending}
              aria-label={t(
                isAbsent
                  ? "classStudentsModal.markPresent"
                  : "classStudentsModal.markAbsent",
              )}
              title={t(
                isAbsent
                  ? "classStudentsModal.markPresent"
                  : "classStudentsModal.markAbsent",
              )}
              className={`transition cursor-pointer disabled:opacity-50 ${
                isAbsent
                  ? "text-green-700 hover:text-green-900"
                  : "text-red-600 hover:text-red-800"
              }`}
            >
              {isAbsent ? <UserCheck size={20} /> : <UserX size={20} />}
            </button>
          )
        ) : (
          !isAbsent && (
            <button
              onClick={onDelete}
              disabled={isPending}
              aria-label={t("classStudentsModal.removeStudent")}
              className="text-red-600 hover:text-red-800 transition cursor-pointer disabled:opacity-50"
            >
              <Trash2 size={20} />
            </button>
          )
        )}
      </div>
    </div>
  );
}
