import { useState } from "react";
import { useQuery, useMutation } from "@tanstack/react-query";
import { FaChevronLeft, FaChevronRight } from "react-icons/fa";
import MainLayout from "../layouts/main-layout";
import Loading from "../components/loading";
import PaymentCard from "../components/payments/payment-card";
import SearchInput from "../components/inputs/search-input";
import PaymentDataModal from "../components/payments/payment-data-modal";
import {
  createMercadoPagoTenantPayment,
  getMyPayments,
  getTurnoFacilPaymentData,
} from "../services/payment";
import { getMyTenants } from "../services/tenant";
import TenantPaymentCard from "../components/payments/tenant-payment-card";
import ToggleInput from "../components/toggle-input";
import { Link } from "wouter";
import BlackButton from "../components/buttons/black-button";
import { useAuthStore } from "../store/auth-store";
import { useTranslation } from "react-i18next";
import { formatMonthYear } from "../utils/formatting";
import useDebouncedValue from "../hooks/useDebouncedValue";

export default function MyPayments() {
  const { t } = useTranslation();
  const now = new Date();
  const { isAuthenticated } = useAuthStore();

  const [selectedMonth, setSelectedMonth] = useState(now.getMonth() + 1);

  const [selectedYear, setSelectedYear] = useState(now.getFullYear());

  const [openModal, setOpenModal] = useState(false);
  const [selectedTenant, setSelectedTenant] = useState(null);
  const [paymentSearchInput, setPaymentSearchInput] = useState("");
  const paymentSearch = useDebouncedValue(paymentSearchInput.trim());

  const [showInactive, setShowInactive] = useState(false);
  const monthDate = new Date(selectedYear, selectedMonth - 1, 1);
  const monthYear = formatMonthYear(monthDate);

  const {
    data: myPayments = [],
    isLoading,
    isError,
  } = useQuery({
    queryKey: ["myPayments", selectedYear, selectedMonth, paymentSearch],
    queryFn: () => getMyPayments(selectedYear, selectedMonth, paymentSearch),
    placeholderData: (previousPayments, previousQuery) =>
      previousQuery?.queryKey[1] === selectedYear &&
      previousQuery?.queryKey[2] === selectedMonth
        ? previousPayments
        : undefined,
  });

  const { data: turnoFacilPaymentData } = useQuery({
    queryKey: ["turnoFacilPaymentData"],
    queryFn: getTurnoFacilPaymentData,
  });

  const { data: myTenants = [], isLoading: isLoadingTenants } = useQuery({
    queryKey: ["myOwnedTenants"],
    queryFn: () => getMyTenants(false),
  });

  const mercadoPagoMutation = useMutation({
    mutationFn: (tenantId) => createMercadoPagoTenantPayment(tenantId),

    onSuccess: (data) => {
      window.location.href = data.checkoutUrl;
    },

    onError: (error) => {
      console.error("Error al crear el pago con Mercado Pago:", error);
    },
  });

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

  const openTransferModal = (tenant) => {
    setSelectedTenant(tenant);
    setOpenModal(true);
  };

  const closeTransferModal = () => {
    setOpenModal(false);
    setSelectedTenant(null);
  };

  return (
    <MainLayout>
      <div className="w-full max-w-6xl mt-12 flex-col flex gap-7">
        <div>
          <h1 className="text-4xl min-[900px]:text-5xl font-bold">
            {t("myPayments.title")}
          </h1>

          <p className="text-gray-500 mt-3">
            {t("myPayments.description")}
          </p>
        </div>
        {!isAuthenticated ? (
          <div className="flex flex-col gap-3 w-[90%] max-w-202.25">
            <span>{t("myPayments.signInRequired")}</span>
            <Link href="/iniciar-sesion">
              <BlackButton text={t("auth.signIn")} wfit textSmall />
            </Link>
          </div>
        ) : (
          <>
            {myTenants?.some((t) => t.isActive === false) && (
              <ToggleInput
                state={showInactive}
                setState={setShowInactive}
                text={t("myPayments.showInactive")}
                gap={4}
              />
            )}
            {isLoadingTenants ? (
              <Loading />
            ) : (
              myTenants.length > 0 && (
                <div>
                  <h2 className="text-2xl font-semibold">
                    {t("myPayments.businesses")}
                  </h2>

                  <div className="grid gap-6 mt-6 sm:grid-cols-2">
                    {myTenants
                      ?.filter((t) => t.isActive || showInactive)
                      .filter((t) => t.role !== "Professor")
                      .map((tenant) => (
                        <TenantPaymentCard
                          key={tenant.id}
                          tenant={tenant}
                          turnoFacilPaymentData={turnoFacilPaymentData}
                          mercadoPagoMutation={mercadoPagoMutation}
                          openTransferModal={openTransferModal}
                        />
                      ))}
                  </div>
                </div>
              )
            )}
            <div className="flex items-center justify-center gap-4 mt-10">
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
            {isLoading ? (
              <Loading />
            ) : isError ? (
              <div className="rounded-lg border border-red-300 bg-red-50 p-4 text-red-700 mt-8">
                {t("myPayments.loadError")}
              </div>
            ) : (
              <>
                <div className="mt-8">
                  <h2 className="text-2xl font-semibold">
                    {t("myPayments.history")}
                  </h2>

                  <p className="text-gray-500 mt-1">
                    {t("adminPayments.count", {
                      count: myPayments.length,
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
                  {myPayments.length > 0 ? (
                    myPayments.map((p) => (
                      <PaymentCard key={p.id} payment={p} showUser={false} />
                    ))
                  ) : (
                    <div className="sm:col-span-2 xl:col-span-3 text-center py-12 text-gray-500">
                      {paymentSearch
                        ? t("payments.noSearchResults")
                        : t("myPayments.empty", { monthYear })}
                    </div>
                  )}
                </div>
              </>
            )}
          </>
        )}
      </div>

      {openModal && selectedTenant && (
        <PaymentDataModal
          name={
            selectedTenant.role === "Student"
              ? selectedTenant.name
              : "TurnoFácil"
          }
          close={closeTransferModal}
          price={selectedTenant.planPrice}
          paymentData={
            selectedTenant.role === "Student"
              ? {
                  alias: selectedTenant.alias,
                  cbu: selectedTenant.cbu,
                }
              : turnoFacilPaymentData
          }
        />
      )}
    </MainLayout>
  );
}
