import { request } from "./api";

export const assignStudent = (data) =>
  request("post", "/students/assign", data);

export const createStudent = (data) =>
  request("post", "/students", data);

export const getStudents = (params) =>
  request("get", "/students", null, params);

export const getStudentById = (id) => request("get", `/students/${id}`);

export const deleteStudent = (id) => request("delete", `/students/${id}`);

export const updateStudent = (id, data) =>
  request("put", `/students/${id}`, data);

export const getStudentByUser = (tenantId) =>
  request("get", `/students/me/${tenantId}`);

export const getPendingPaymentStudents = (tenantId, search) =>
  request("get", `/students/pending-payment/${tenantId}`, null, { search });

export const assignAdditionalClasses = (studentId, quantity) =>
  request("post", `/students/${studentId}/additional-classes`, { quantity });
