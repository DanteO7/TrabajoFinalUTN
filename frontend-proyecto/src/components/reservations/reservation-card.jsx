import { CalendarDays, Clock3 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { getLocale } from "../../utils/formatting";

export default function ReservationCard({ reservation, onClick }) {
  const { t } = useTranslation();
  const completed = reservation.reservationStatus === "Completed";
  const absent = reservation.reservationStatus === "Absent";
  const formatDateWithDay = (dateString) => {
    const [year, month, day] = dateString.split("T")[0].split("-");
    const date = new Date(year, month - 1, day);

    const dayName = date.toLocaleDateString(getLocale(), { weekday: "long" });
    const dateFormatted = date.toLocaleDateString(getLocale());

    return `${dayName.charAt(0).toUpperCase() + dayName.slice(1)} ${dateFormatted}`;
  };
  return (
    <div
      onClick={onClick}
      className="cursor-pointer rounded-lg border border-gray-400 bg-[#efecf0] p-5 shadow-md hover:shadow-xl hover:-translate-y-1 transition] duration-300"
    >
      <div className="flex justify-between items-start">
        <div>
          <h3 className="text-xl font-semibold">
            {reservation.class.activityName}
          </h3>

          <p className="text-gray-700 text-[17px] mt-1">
            {reservation.class.professor.user.name}{" "}
            {reservation.class.professor.user.surname}
          </p>
          {reservation.tenant?.name && (
            <p className="text-sm text-gray-500 mt-1">
              {reservation.tenant.name}
            </p>
          )}
        </div>
      </div>

      <div className="flex gap-2 mt-5 text-gray-700 justify-between items-center">
        <div>
          <div className="flex items-center gap-2">
            <CalendarDays size={18} />
            {formatDateWithDay(reservation.class.date)}
          </div>

          <div className="flex items-center gap-2">
            <Clock3 size={18} />
            {reservation.class.startTime.slice(0, 5)} -{" "}
            {reservation.class.endTime.slice(0, 5)}
          </div>
        </div>
        <span
          className={`rounded-full px-3 py-1 text-sm ${
            absent
              ? "bg-red-100 text-red-700"
              : reservation.reservationStatus === "Completed"
              ? "bg-green-100 text-green-700"
              : "bg-yellow-100 text-yellow-700"
          }`}
        >
          {absent
            ? t("reservations.absent")
            : completed
              ? t("reservations.completed")
              : t("reservations.pending")}
        </span>
      </div>
    </div>
  );
}
