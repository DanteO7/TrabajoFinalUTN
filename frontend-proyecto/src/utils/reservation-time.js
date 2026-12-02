export const getCancellationDeadlineMinutes = (configuredMinutes) => {
  const minutes = Number(configuredMinutes);
  return minutes > 0 ? minutes : 20;
};

export const getClassStartTimestamp = (date, startTime) => {
  const classDate = date?.slice(0, 10);
  const classTime = startTime?.slice(0, 8) || "00:00:00";

  if (!classDate) {
    return Number.NaN;
  }

  return new Date(`${classDate}T${classTime}`).getTime();
};

export const isCancellationDeadlineReached = (
  classStartTimestamp,
  deadlineMinutes,
  now = Date.now(),
) =>
  !Number.isFinite(classStartTimestamp) ||
  now >= classStartTimestamp - deadlineMinutes * 60 * 1000;
