import { IoArrowBack } from "react-icons/io5";
import { Link as LinkIcon } from "lucide-react";
import MainLayout from "../../layouts/main-layout";
import { useLocation } from "wouter";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  connectMercadoPago,
  disconnectMercadoPago,
  getMercadoPagoStatus,
} from "../../services/mercado-pago";
import Loading from "../../components/loading";
import BlackButton from "../../components/buttons/black-button";
import { useHasPermission, useTenantStore } from "../../store/tenant-store";
import {
  getTenantPayments,
  getMyPaymentsByTenant,
  getMyTenantPaymentStatus,
  createMercadoPagoStudentPayment,
} from "../../services/payment";
import PaymentForm from "../../components/payments/payment-form";
import { SiMercadopago } from "react-icons/si";
import { useMediaQuery } from "../../hooks/useMediaQuery";
import PaymentCard from "../../components/payments/payment-card";
import { useState } from "react";
import { FaChevronLeft, FaChevronRight } from "react-icons/fa";
import PaymentDataModal from "../../components/payments/payment-data-modal";
import RedButton from "../../components/buttons/red-button";
import SuccessModal from "../../components/modals/success-modal";
import ErrorModal from "../../components/modals/error-modal";
import { useTranslation } from "react-i18next";
import { formatCurrency, formatMonthYear } from "../../utils/formatting";
import SearchInput from "../../components/inputs/search-input";
import useDebouncedValue from "../../hooks/useDebouncedValue";

export default function Payments({ tenantId }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();

  const [, setLocation] = useLocation();
  const isSmallScreen = useMediaQuery("(min-width: 700px)");

  const [openCreateModal, setOpenCreateModal] = useState(false);
  const now = new Date();
  const [selectedMonth, setSelectedMonth] = useState(now.getMonth() + 1);
  const [selectedYear, setSelectedYear] = useState(now.getFullYear());
  const [openModal, setOpenModal] = useState(false);
  const [paymentSearchInput, setPaymentSearchInput] = useState("");
  const paymentSearch = useDebouncedValue(paymentSearchInput.trim());

  const userTenantPermissions = useTenantStore(
    (state) => state.userPermissionsInTenant[tenantId],
  );

  const rolesLoaded = !!userTenantPermissions;

  const hasAccessToTenant = userTenantPermissions?.hasAccessToTenant === true;

  const roles = (userTenantPermissions?.roles || []).map((role) =>
    role.toUpperCase(),
  );

  const isTenant = roles.includes("TENANT");
  const isProfessor = roles.includes("PROFESSOR");
  const isStudent = roles.includes("STUDENT");

  const canReadPayments = useHasPermission(tenantId, "PAYMENT_READ");

  const canCreatePayments = useHasPermission(tenantId, "PAYMENT_CREATE");

  const canSeeReceivedPayments = (isTenant || isProfessor) && canReadPayments;

  const canSeeOwnPayments = isStudent && !isTenant && !isProfessor;

  const [backendError, setBackendError] = useState();
  const [errorModal, setErrorModal] = useState(false);
  const [successMessage, setSuccessMessage] = useState();
  const [successModal, setSuccessModal] = useState(false);

  const disconnectMutation = useMutation({
    mutationKey: ["disconnectMercadoPago"],
    mutationFn: () => disconnectMercadoPago(tenantId),
    onSuccess: () => {
      queryClient.invalidateQueries(["mercadoPagoStatus", tenantId]);

      setSuccessMessage(t("tenantPayments.disconnectSuccess"));

      setSuccessModal(true);
      setBackendError(null);

      setTimeout(() => {
        setSuccessModal(false);
      }, 2000);
    },
    onError: (error) => {
      const data = error?.response?.data;

      let msg = t("tenantPayments.disconnectError");

      if (typeof data === "string") {
        msg = data;
      } else if (data?.errors) {
        msg = Object.values(data.errors).flat().join(" - ");
      } else if (data?.title) {
        msg = data.title;
      }

      setBackendError(msg);
      setErrorModal(true);
    },
  });

  const {
    data: tenantPayments = [],
    isLoading: isLoadingTenantPayments,
    isError: isTenantPaymentsError,
  } = useQuery({
    queryKey: [
      "tenantPayments",
      tenantId,
      selectedYear,
      selectedMonth,
      paymentSearch,
    ],
    queryFn: () =>
      getTenantPayments(tenantId, selectedYear, selectedMonth, paymentSearch),
    placeholderData: (previousPayments, previousQuery) =>
      previousQuery?.queryKey[1] === tenantId &&
      previousQuery?.queryKey[2] === selectedYear &&
      previousQuery?.queryKey[3] === selectedMonth
        ? previousPayments
        : undefined,
    enabled: rolesLoaded && hasAccessToTenant && canSeeReceivedPayments,
  });

  const {
    data: myTenantPayments = [],
    isLoading: isLoadingMyTenantPayments,
    isError: isMyTenantPaymentsError,
  } = useQuery({
    queryKey: [
      "myTenantPayments",
      tenantId,
      selectedYear,
      selectedMonth,
      paymentSearch,
    ],
    queryFn: () =>
      getMyPaymentsByTenant(
        tenantId,
        selectedYear,
        selectedMonth,
        paymentSearch,
      ),
    placeholderData: (previousPayments, previousQuery) =>
      previousQuery?.queryKey[1] === tenantId &&
      previousQuery?.queryKey[2] === selectedYear &&
      previousQuery?.queryKey[3] === selectedMonth
        ? previousPayments
        : undefined,
    enabled: rolesLoaded && hasAccessToTenant && canSeeOwnPayments,
  });

  const {
    data: myTenantStatus,
    isLoading: isLoadingMyTenantStatus,
    isError: isMyTenantStatusError,
  } = useQuery({
    queryKey: ["myTenantStatus", tenantId],
    queryFn: () => getMyTenantPaymentStatus(tenantId),
    enabled: rolesLoaded && hasAccessToTenant && canSeeOwnPayments,
  });

  const { data: mercadoPagoStatus, isLoading: isLoadingMercadoPago } = useQuery(
    {
      queryKey: ["mercadoPagoStatus", tenantId],
      queryFn: () => getMercadoPagoStatus(tenantId),
      enabled: rolesLoaded && hasAccessToTenant && isTenant,
    },
  );

  const tenantName =
    myTenantStatus?.tenantName ||
    tenantPayments[0]?.tenantName ||
    t("tenantPayments.myBusiness");
  const monthDate = new Date(selectedYear, selectedMonth - 1, 1);
  const monthYear = formatMonthYear(monthDate);

  const isLoading = canSeeReceivedPayments
    ? isLoadingTenantPayments || isLoadingMercadoPago
    : canSeeOwnPayments
      ? isLoadingMyTenantPayments || isLoadingMyTenantStatus
      : false;

  const isError = canSeeReceivedPayments
    ? isTenantPaymentsError
    : canSeeOwnPayments
      ? isMyTenantPaymentsError || isMyTenantStatusError
      : false;

  const goToPreviousMonth = () => {
    if (selectedMonth === 1) {
      setSelectedMonth(12);
      setSelectedYear((year) => year - 1);
    } else {
      setSelectedMonth((month) => month - 1);
    }
  };

  const goToNextMonth = () => {
    if (selectedMonth === 12) {
      setSelectedMonth(1);
      setSelectedYear((year) => year + 1);
    } else {
      setSelectedMonth((month) => month + 1);
    }
  };

  const mercadoPagoMutation = useMutation({
    mutationFn: () => createMercadoPagoStudentPayment(tenantId),

    onSuccess: (data) => {
      window.location.href = data.checkoutUrl;
    },

    onError: (error) => {
      console.error("Error al crear el pago con Mercado Pago:", error);
    },
  });

  return (
    <MainLayout>
      <div className="w-full max-w-6xl mt-12">
        <button
          onClick={() => setLocation(`/mi-espacio/${tenantId}`)}
          className="text-gray-500 hover:text-black transition flex items-center gap-2 mb-6 cursor-pointer"
        >
          <IoArrowBack color="#fc697b" />
          {t("common.back")}
        </button>

        {!rolesLoaded ? (
          <Loading />
        ) : !hasAccessToTenant ? (
          <div className="rounded-lg border border-red-300 bg-red-50 p-4 text-red-700">
            {t("tenantPayments.accessDenied")}
          </div>
        ) : isError ? (
          <div className="rounded-lg border border-red-300 bg-red-50 p-4 text-red-700">
            {t("tenantPayments.accessDenied")}
          </div>
        ) : (
          <>
            <div>
              <h1 className="text-4xl min-[900px]:text-5xl font-bold">
                {t("tenantPayments.title")}
              </h1>

              <p className="text-gray-500 mt-3">
                {canSeeReceivedPayments
                  ? t("tenantPayments.businessDescription")
                  : t("tenantPayments.studentDescription")}
              </p>
            </div>

            {isLoading ? (
              <Loading />
            ) : (
              <>
                {canSeeReceivedPayments && (
                  <>
                    {isTenant && (
                      <div className="mt-8 rounded-lg bg-[#EFECF0] border border-gray-400 p-6 shadow-md">
                        <div className="flex flex-col min-[700px]:grid min-[700px]:grid-cols-2 items-center min-[700px]:justify-between gap-5">
                          <div className="flex gap-5 items-center">
                            <SiMercadopago
                              className="hidden min-[900px]:flex"
                              size={40}
                            />

                            <div>
                              <div className="flex gap-3 items-center">
                                <SiMercadopago
                                  className="flex min-[900px]:hidden"
                                  size={40}
                                />

                                <h2 className="text-xl font-semibold">
                                  Mercado Pago
                                </h2>
                              </div>

                              {mercadoPagoStatus?.connected ? (
                                <p className="text-green-600 mt-1">
                                  {t("tenantPayments.connected")}
                                </p>
                              ) : (
                                <p className="text-gray-500 mt-1">
                                  {t("tenantPayments.connectPrompt")}
                                </p>
                              )}
                            </div>
                          </div>

                          {mercadoPagoStatus?.connected ? (
                            <div className="flex gap-3 max-[700px]:flex-col justify-self-end max-[700px]:w-full">
                              <BlackButton
                                text={t("tenantPayments.accountConnected")}
                                img={<LinkIcon size={18} />}
                                textSmall={true}
                                wfit={isSmallScreen}
                                disabled={true}
                              />

                              <RedButton
                                text={
                                  disconnectMutation.isPending
                                    ? t("tenantPayments.disconnecting")
                                    : t("tenantPayments.disconnect")
                                }
                                textSmall={true}
                                wfit={isSmallScreen}
                                disabled={disconnectMutation.isPending}
                                onClick={() => disconnectMutation.mutate()}
                              />
                            </div>
                          ) : (
                            <div className="justify-self-end max-[700px]:w-full">
                              <BlackButton
                                text={t("tenantPayments.connect")}
                                img={<LinkIcon size={18} />}
                                textSmall={true}
                                wfit={isSmallScreen}
                                onClick={() => connectMercadoPago(tenantId)}
                              />
                            </div>
                          )}
                        </div>
                      </div>
                    )}

                    <div className="flex items-center justify-center gap-4 mt-11">
                      <button
                        onClick={goToPreviousMonth}
                        className="p-2 rounded-full transition cursor-pointer"
                        aria-label={t("adminPayments.previousMonth")}
                      >
                        <FaChevronLeft size={22} color="#fc697b" />
                      </button>

                      <div className="min-w-47.5 text-center">
                        <p className="max-[900px]:text-[22px] text-[27px] font-semibold">
                          {monthYear}
                        </p>
                      </div>

                      <button
                        onClick={goToNextMonth}
                        className="p-2 rounded-full transition cursor-pointer"
                        aria-label={t("adminPayments.nextMonth")}
                      >
                        <FaChevronRight size={22} color="#fc697b" />
                      </button>
                    </div>

                    <div className="flex flex-col min-[700px]:flex-row min-[700px]:items-center min-[700px]:justify-between gap-4 mt-4">
                      <div>
                        <h2 className="text-2xl font-semibold">
                          {t("tenantPayments.received")}
                        </h2>

                        <p className="text-gray-500 mt-1">
                          {t("adminPayments.count", {
                            count: tenantPayments.length,
                            monthYear,
                          })}
                        </p>
                      </div>

                      {canCreatePayments && (
                        <BlackButton
                          text={t("tenantPayments.register")}
                          onClick={() => setOpenCreateModal(true)}
                          textSmall={true}
                          wfit={true}
                        />
                      )}
                    </div>

                    <SearchInput
                      className="mt-6"
                      value={paymentSearchInput}
                      onChange={setPaymentSearchInput}
                      placeholder={t("payments.searchByPayer")}
                    />

                    <div className="grid gap-6 mt-8 sm:grid-cols-2 xl:grid-cols-3">
                      {tenantPayments.length > 0 ? (
                        tenantPayments.map((p) => (
                          <PaymentCard
                            key={p.id}
                            payment={p}
                            showUser={true}
                            tenantId={tenantId}
                          />
                        ))
                      ) : (
                        <div className="sm:col-span-2 xl:col-span-3 text-center py-12 text-gray-500">
                          {paymentSearch
                            ? t("payments.noSearchResults")
                            : t("adminPayments.empty", { monthYear })}
                        </div>
                      )}
                    </div>
                  </>
                )}
                {canSeeOwnPayments && (
                  <>
                    <div className="mt-8 bg-[#EFECF0] rounded-lg border border-gray-400 p-6 shadow-md">
                      <div className="flex flex-col min-[700px]:flex-row min-[700px]:items-center min-[700px]:justify-between gap-6">
                        <div>
                          <h2 className="text-2xl font-semibold">
                            {tenantName}
                          </h2>

                          <p className="text-gray-500 mt-1">
                            {myTenantStatus?.planName}
                          </p>
                        </div>

                        <div className="min-[700px]:text-right">
                          <p className="text-gray-500">
                            {t("tenantPayments.monthlyFee")}
                          </p>

                          <p className="text-2xl font-semibold">
                            {formatCurrency(myTenantStatus?.planPrice)}
                          </p>
                        </div>
                      </div>
                    </div>

                    <div className="mt-6 bg-[#EFECF0] rounded-lg border border-gray-400 p-6 shadow-md">
                      <h2 className="text-xl font-semibold">
                        {t("tenantPayments.feeStatus")}
                      </h2>

                      <div className="mt-4">
                        {myTenantStatus?.monthlyFeeStatus === "Paid" ? (
                          <div>
                            <p className="text-green-600 font-semibold">
                              {t("tenantPayments.feePaid")}
                            </p>

                            <p className="text-gray-500 mt-1">
                              {t("tenantPayments.feePaidDescription")}
                            </p>
                          </div>
                        ) : (
                          <div>
                            <p className="text-red-600 font-semibold">
                              {t("tenantPayments.feePending")}
                            </p>

                            <p className="text-gray-500 mt-1">
                              {t("tenantPayments.feePendingDescription")}
                            </p>

                            <div className="flex max-[550px]:flex-col gap-3 mt-5 min-[600px]:max-w-116">
                              {myTenantStatus?.mercadoPagoConnected && (
                                <BlackButton
                                  text={
                                    mercadoPagoMutation.isPending
                                      ? t("tenantPayments.generatingPayment")
                                      : t("tenantPayments.payMercadoPago")
                                  }
                                  img={<SiMercadopago size={20} />}
                                  textSmall={true}
                                  onClick={mercadoPagoMutation.mutate}
                                  disabled={mercadoPagoMutation.isPending}
                                />
                              )}
                              <BlackButton
                                text={t("tenantPayments.transferDetails")}
                                textSmall={true}
                                onClick={() => setOpenModal(true)}
                              />
                            </div>

                            {!myTenantStatus?.mercadoPagoConnected && (
                              <p className="text-gray-500 mt-4">
                                {t("tenantPayments.mercadoPagoUnavailable")}
                              </p>
                            )}
                          </div>
                        )}
                      </div>
                    </div>

                    <div className="flex items-center justify-center gap-4 mt-11">
                      <button
                        onClick={goToPreviousMonth}
                        className="p-2 rounded-full transition cursor-pointer"
                        aria-label={t("adminPayments.previousMonth")}
                      >
                        <FaChevronLeft size={22} color="#fc697b" />
                      </button>

                      <div className="min-w-47.5 text-center">
                        <p className="max-[900px]:text-[22px] text-[27px] font-semibold">
                          {monthYear}
                        </p>
                      </div>

                      <button
                        onClick={goToNextMonth}
                        className="p-2 rounded-full transition cursor-pointer"
                        aria-label={t("adminPayments.nextMonth")}
                      >
                        <FaChevronRight size={22} color="#fc697b" />
                      </button>
                    </div>

                    <div className="mt-4">
                      <h2 className="text-2xl font-semibold">
                        {t("tenantPayments.myPaymentsFor", {
                          tenant: tenantName,
                        })}
                      </h2>

                      <p className="text-gray-500 mt-1">
                        {t("adminPayments.count", {
                          count: myTenantPayments.length,
                          monthYear,
                        })}
                      </p>
                    </div>

                    <SearchInput
                      className="mt-6"
                      value={paymentSearchInput}
                      onChange={setPaymentSearchInput}
                      placeholder={t("payments.searchByPayer")}
                    />

                    <div className="grid gap-6 mt-8 sm:grid-cols-2 xl:grid-cols-3">
                      {myTenantPayments.length > 0 ? (
                        myTenantPayments.map((p) => (
                          <PaymentCard
                            key={p.id}
                            payment={p}
                            showUser={false}
                            tenantId={tenantId}
                          />
                        ))
                      ) : (
                        <div className="sm:col-span-2 xl:col-span-3 text-center py-12 text-gray-500">
                          {paymentSearch
                            ? t("payments.noSearchResults")
                            : t("adminPayments.empty", { monthYear })}
                        </div>
                      )}
                    </div>
                  </>
                )}
              </>
            )}
          </>
        )}
      </div>

      {openCreateModal && (
        <PaymentForm
          tenantId={tenantId}
          close={() => setOpenCreateModal(false)}
        />
      )}

      {openModal && (
        <PaymentDataModal
          name={tenantName}
          close={() => setOpenModal(false)}
          price={
            canSeeReceivedPayments
              ? tenantPayments[0]?.tenantPlan?.price
              : myTenantStatus?.planPrice
          }
          paymentData={{
            alias: myTenantStatus?.alias,
            cbu: myTenantStatus?.cbu,
          }}
        />
      )}

      {errorModal && (
        <ErrorModal
          close={() => setErrorModal(false)}
          message={backendError}
          isSuccesOrError={true}
        />
      )}

      {successModal && (
        <SuccessModal
          close={() => setSuccessModal(false)}
          message={successMessage}
          isSuccesOrError={true}
        />
      )}
    </MainLayout>
  );
}
