import { Info, Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";

export default function ClassStudentCard({
  student,
  onDelete,
  isPending,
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
        isStudentOrigin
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
        <button
          onClick={onDelete}
          disabled={isPending}
          aria-label={t("classStudentsModal.removeStudent")}
          className="text-red-600 hover:text-red-800 transition cursor-pointer disabled:opacity-50"
        >
          <Trash2 size={20} />
        </button>
      </div>
    </div>
  );
}
