import { X } from "lucide-react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";

import Modal from "../modals/modal";
import Loading from "../loading";
import ErrorModal from "../modals/error-modal";
import SuccessModal from "../modals/success-modal";

import { getStudentsByClass } from "../../services/class";
import {
  deleteReservation,
  markReservationAbsent,
  markReservationPresent,
} from "../../services/reservation";
import ConfirmModal from "../modals/confirm-modal";
import ClassStudentCard from "./class-student-card";
import AddStudentToClassModal from "./add-student-to-class-modal";
import WhiteButton from "../buttons/white-button";
import BlackButton from "../buttons/black-button";
import {
  getClassTemplates,
  removeStudentFromClassTemplate,
} from "../../services/class-template";
import { useTranslation } from "react-i18next";
import { formatNumber } from "../../utils/formatting";
import { useHasPermission, useTenantStore } from "../../store/tenant-store";

const argentinaDateTimeFormatter = new Intl.DateTimeFormat("en-CA", {
  timeZone: "America/Argentina/Buenos_Aires",
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
  hour: "2-digit",
  minute: "2-digit",
  second: "2-digit",
  hourCycle: "h23",
});
const isClassStarted = (date, startTime, timestamp) => {
  const argentinaNowParts = argentinaDateTimeFormatter.formatToParts(
    new Date(timestamp),
  );
  const nowParts = Object.fromEntries(
    argentinaNowParts
      .filter((part) => part.type !== "literal")
      .map(({ type, value }) => [type, value]),
  );
  const argentinaNow = `${nowParts.year}-${nowParts.month}-${nowParts.day}T${nowParts.hour}:${nowParts.minute}:${nowParts.second}`;
  const normalizedStartTime =
    startTime.length === 5 ? `${startTime}:00` : startTime.slice(0, 8);

  return `${date.split("T")[0]}T${normalizedStartTime}` <= argentinaNow;
};

export default function ClassStudentsModal({
  currentClass,
  tenantId,
  maxCapacity,
  close,
  formatDateWithDay,
  decreaseReservationCount,
  increaseReservationCount,
  isTemplate = false,
  onClassUpdated,
}) {
  const { t } = useTranslation();
  const classId = currentClass.id;
  const queryClient = useQueryClient();
  const canChangeReservationStatus = useHasPermission(
    tenantId,
    "RESERVATION_CHANGE_STATUS",
  );
  const roles = useTenantStore(
    (state) => state.userPermissionsInTenant[tenantId]?.roles,
  );
  const canMarkAbsent =
    canChangeReservationStatus &&
    (roles?.includes("Tenant") || roles?.includes("Professor"));
  const [currentTime, setCurrentTime] = useState(null);

  const [backendError, setBackendError] = useState();
  const [errorModal, setErrorModal] = useState(false);

  const [successMessage, setSuccessMessage] = useState();
  const [successModal, setSuccessModal] = useState(false);

  const [reservationToDelete, setReservationToDelete] = useState(null);
  const [attendanceChange, setAttendanceChange] = useState(null);
  const [openAddStudentModal, setOpenAddStudentModal] = useState(false);
  const classStarted =
    !isTemplate &&
    currentTime !== null &&
    isClassStarted(currentClass.date, currentClass.startTime, currentTime);

  useEffect(() => {
    if (isTemplate) return undefined;

    const initialTimeId = window.setTimeout(() => {
      setCurrentTime(Date.now());
    }, 0);
    const intervalId = window.setInterval(() => {
      setCurrentTime(Date.now());
    }, 250);
    return () => {
      window.clearTimeout(initialTimeId);
      window.clearInterval(intervalId);
    };
  }, [isTemplate]);

  const { data: students = [], isLoading } = useQuery({
    queryKey: ["classStudents", classId],
    queryFn: () => getStudentsByClass(classId),
    enabled: !isTemplate,
  });

  const displayedStudents = isTemplate ? currentClass.students : students;

  const deleteMutation = useMutation({
    mutationFn: (student) =>
      isTemplate
        ? removeStudentFromClassTemplate(classId, student.studentId)
        : deleteReservation(student.reservationId),

    onSuccess: async () => {
      if (isTemplate) {
        const updatedClassTemplates = await queryClient.fetchQuery({
          queryKey: ["getClassTemplates", tenantId],
          queryFn: getClassTemplates,
        });

        const updatedClass = updatedClassTemplates.find(
          (classTemplate) => classTemplate.id === classId,
        );

        if (updatedClass) {
          onClassUpdated(updatedClass);
        }

        setReservationToDelete(null);
        setSuccessMessage(t("classStudentsModal.templateRemoveSuccess"));
        setSuccessModal(true);

        setTimeout(() => {
          setSuccessModal(false);
        }, 2000);

        return;
      }

      queryClient.invalidateQueries({
        queryKey: ["classStudents", classId],
      });

      queryClient.invalidateQueries({
        queryKey: ["getClasses"],
      });

      decreaseReservationCount(1);

      setReservationToDelete(null);
      setSuccessMessage(t("classStudentsModal.removeSuccess"));
      setSuccessModal(true);

      setTimeout(() => {
        setSuccessModal(false);
      }, 2000);
    },

    onError: (error) => {
      const data = error?.response?.data;

      let msg = t("classStudentsModal.error");

      if (typeof data === "string") {
        msg = data;
      } else if (data?.errors) {
        msg = Object.values(data.errors).flat().join(" - ");
      } else if (data?.message) {
        msg = data.message;
      }

      setReservationToDelete(null);
      setBackendError(msg);
      setErrorModal(true);
    },
  });

  const attendanceMutation = useMutation({
    mutationFn: ({ student, action }) =>
      action === "present"
        ? markReservationPresent(classId, student.reservationId)
        : markReservationAbsent(classId, student.reservationId),
    onSuccess: (_, { action }) => {
      queryClient.invalidateQueries({
        queryKey: ["classStudents", classId],
      });
      queryClient.invalidateQueries({
        queryKey: ["getClasses"],
      });
      queryClient.invalidateQueries({
        queryKey: ["getMyAbsences"],
      });
      queryClient.invalidateQueries({
        queryKey: ["tenantStatistics", tenantId],
      });

      setAttendanceChange(null);
      setSuccessMessage(
        t(
          action === "present"
            ? "classStudentsModal.presentSuccess"
            : "classStudentsModal.absentSuccess",
        ),
      );
      setSuccessModal(true);

      setTimeout(() => {
        setSuccessModal(false);
      }, 2000);
    },
    onError: (error) => {
      const data = error?.response?.data;

      let msg = t("classStudentsModal.error");

      if (typeof data === "string") {
        msg = data;
      } else if (data?.errors) {
        msg = Object.values(data.errors).flat().join(" - ");
      } else if (data?.message) {
        msg = data.message;
      }

      setAttendanceChange(null);
      setBackendError(msg);
      setErrorModal(true);
    },
  });

  return (
    <Modal open onClose={close}>
      <button
        onClick={close}
        aria-label={t("common.close")}
        className="absolute top-4 right-4 text-gray-500 hover:text-black cursor-pointer"
      >
        <X size={20} />
      </button>
      <h2 className="text-2xl font-semibold text-center">
        {t("classStudentsModal.title")}
      </h2>

      <div className="flex justify-center items-center">
        <div></div>
        <p className=" text-center text-gray-500 mt-2">
          {t("classStudentsModal.studentCount", {
            count: formatNumber(displayedStudents?.length ?? 0),
            capacity: formatNumber(maxCapacity),
          })}
        </p>
      </div>

      {!isTemplate && isLoading ? (
        <div className="mt-8">
          <Loading />
        </div>
      ) : displayedStudents?.length === 0 ? (
        <div className="mt-8 text-center text-gray-500">
          {t("classStudentsModal.empty")}
        </div>
      ) : (
        <div className="space-y-3 mt-8 max-h-100 overflow-y-auto">
          {displayedStudents?.map((student) => (
            <ClassStudentCard
              key={student.studentId}
              student={student}
              currentClass={currentClass}
              formatDateWithDay={formatDateWithDay}
              onDelete={() => setReservationToDelete(student)}
              onMarkAbsent={() =>
                setAttendanceChange({ student, action: "absent" })
              }
              onMarkPresent={() =>
                setAttendanceChange({ student, action: "present" })
              }
              classStarted={classStarted}
              canMarkAbsent={canMarkAbsent}
              isAbsent={student.reservationStatus === "Absent"}
              isPending={
                deleteMutation.isPending || attendanceMutation.isPending
              }
              isTemplate={isTemplate}
            />
          ))}
        </div>
      )}
      <div className="grid grid-cols-2 gap-3 mt-8">
        <WhiteButton
          type="button"
          text={t("classStudentsModal.cancel")}
          onClick={close}
          textSmall={true}
        />
        <BlackButton
          text={t("classStudentsModal.add")}
          textSmall={true}
          onClick={() => setOpenAddStudentModal(true)}
        />
      </div>
      {reservationToDelete && (
        <ConfirmModal
          title={
            isTemplate
              ? t("classStudentsModal.deleteStudent")
              : t("classStudentsModal.cancelReservation")
          }
          message={t(
            isTemplate
              ? "classStudentsModal.deleteFromTemplate"
              : "classStudentsModal.cancelStudentReservation",
            {
              name: isTemplate
                ? `${reservationToDelete.studentName} ${reservationToDelete.studentSurname}`
                : reservationToDelete.name,
              day: isTemplate
                ? formatDateWithDay(currentClass.dayOfWeek)
                : formatDateWithDay(currentClass.date),
              startTime: currentClass.startTime.slice(0, 5),
              endTime: currentClass.endTime.slice(0, 5),
            },
          )}
          onConfirm={() => deleteMutation.mutate(reservationToDelete)}
          close={() => setReservationToDelete(null)}
          isPending={deleteMutation.isPending}
        />
      )}
      {attendanceChange && (
        <ConfirmModal
          title={t(
            attendanceChange.action === "present"
              ? "classStudentsModal.markPresentTitle"
              : "classStudentsModal.markAbsentTitle",
          )}
          message={t(
            attendanceChange.action === "present"
              ? "classStudentsModal.markPresentConfirmation"
              : "classStudentsModal.markAbsentConfirmation",
            {
              name: `${attendanceChange.student.name} ${attendanceChange.student.surname}`,
              day: formatDateWithDay(currentClass.date),
              startTime: currentClass.startTime.slice(0, 5),
              endTime: currentClass.endTime.slice(0, 5),
            },
          )}
          confirmText={t(
            attendanceChange.action === "present"
              ? "classStudentsModal.markPresent"
              : "classStudentsModal.markAbsent",
          )}
          onConfirm={() => attendanceMutation.mutate(attendanceChange)}
          close={() => setAttendanceChange(null)}
          isPending={attendanceMutation.isPending}
          pendingText={t("classStudentsModal.updatingAttendance")}
        />
      )}

      {errorModal && (
        <ErrorModal
          close={() => setErrorModal(false)}
          message={backendError}
          isSuccesOrError
        />
      )}

      {successModal && (
        <SuccessModal
          close={() => setSuccessModal(false)}
          message={successMessage}
          isSuccesOrError
        />
      )}
      {openAddStudentModal && (
        <AddStudentToClassModal
          close={() => setOpenAddStudentModal(false)}
          classId={classId}
          tenantId={tenantId}
          increaseReservationCount={increaseReservationCount}
          isTemplate={isTemplate}
          currentClass={currentClass}
          onClassUpdated={onClassUpdated}
        />
      )}
    </Modal>
  );
}
