import { request } from "./api";

export const getMyPayments = (year, month, search) =>
  request("get", "/payments/my-payments", null, { year, month, search });

export const getTenantPayments = (tenantId, year, month, search) =>
  request("get", `/payments/tenant/${tenantId}`, null, {
    year,
    month,
    search,
  });

export const createPayment = (data) => request("post", "/payments", data);

export const updatePayment = (id, data) =>
  request("put", `/payments/${id}`, data);

export const deletePayment = (id) => request("delete", `/payments/${id}`);

export const getTenantPaymentsForAdmin = (year, month, search) =>
  request("get", "/payments/admin/tenants", null, { year, month, search });

export const getMyPaymentsByTenant = (tenantId, year, month, search) =>
  request(
    "get",
    `/payments/my-payments/${tenantId}`,
    null,
    { year, month, search },
  );

export const getMyTenantPaymentStatus = (tenantId) =>
  request("get", `/payments/my-status/${tenantId}`);

export const createMercadoPagoStudentPayment = async (tenantId) => {
  return request("post", `/payments/mercado-pago/student/${tenantId}`);
};

export const createMercadoPagoTenantPayment = (tenantId) =>
  request("post", `/payments/mercado-pago/tenant/${tenantId}`);

export const getPayment = async (paymentId) => {
  return request("get", `/payments/${paymentId}`);
};

export const getMyBusinessPayments = async (year, month) => {
  return request(
    "get",
    `/payments/my-business-payments?year=${year}&month=${month}`,
  );
};

export const getTurnoFacilPaymentData = () =>
  request("get", "/payments/turnofacil/payment-data");
