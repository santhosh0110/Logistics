using ShipFlow.Domain.Entities.Rating;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Domain.Rating;

public sealed record PackageWeightInput(
    int Quantity,
    decimal WeightKg,
    decimal LengthCm,
    decimal WidthCm,
    decimal HeightCm);

public sealed record WeightAndChargeBreakdown(
    decimal EffectiveVolumetricDivisor,
    decimal TotalActualWeightKg,
    decimal TotalVolumetricWeightKg,
    decimal ChargeableWeightKg,
    decimal BaseCharge,
    decimal WeightCharge,
    decimal FuelSurcharge,
    decimal HandlingFee,
    decimal CodFee,
    decimal Subtotal,
    decimal TaxRatePercent,
    decimal TaxAmount,
    decimal GrandTotal,
    IReadOnlyList<decimal> PerPackageUnitVolumetricWeights);

public static class WeightRateCalculator
{
    public static WeightAndChargeBreakdown Calculate(
        IReadOnlyList<PackageWeightInput> packages,
        decimal companyVolumetricDivisor,
        decimal? serviceDivisorOverride,
        RateCard rateCard,
        decimal taxRatePercent,
        PaymentMode paymentMode,
        decimal codAmount)
    {
        if (packages.Count == 0)
        {
            throw new ValidationDomainException("At least one package is required.");
        }

        var divisor = serviceDivisorOverride.HasValue && serviceDivisorOverride.Value > 0m
            ? serviceDivisorOverride.Value
            : companyVolumetricDivisor;

        if (divisor <= 0m)
        {
            throw new ValidationDomainException("Volumetric divisor must be greater than zero.");
        }

        decimal totalActual = 0m;
        decimal totalVolumetric = 0m;
        var unitVolumetricList = new List<decimal>(packages.Count);

        foreach (var pkg in packages)
        {
            if (pkg.Quantity <= 0)
            {
                throw new ValidationDomainException("Package quantity must be greater than zero.");
            }
            if (pkg.WeightKg <= 0m)
            {
                throw new ValidationDomainException("Package weight must be greater than zero.");
            }
            if (pkg.LengthCm < 0m || pkg.WidthCm < 0m || pkg.HeightCm < 0m)
            {
                throw new ValidationDomainException("Package dimensions cannot be negative.");
            }

            var unitVolumetric = decimal.Round(
                (pkg.LengthCm * pkg.WidthCm * pkg.HeightCm) / divisor,
                3,
                MidpointRounding.AwayFromZero);

            unitVolumetricList.Add(unitVolumetric);
            totalActual += decimal.Round(pkg.WeightKg * pkg.Quantity, 3, MidpointRounding.AwayFromZero);
            totalVolumetric += decimal.Round(unitVolumetric * pkg.Quantity, 3, MidpointRounding.AwayFromZero);
        }

        var chargeableWeight = Math.Max(totalActual, totalVolumetric);

        var slab = rateCard.Slabs
            .OrderBy(s => s.MinWeightKg)
            .FirstOrDefault(s => chargeableWeight >= s.MinWeightKg && chargeableWeight <= s.MaxWeightKg)
            ?? throw new ValidationDomainException(
                $"No rate slab matches chargeable weight {chargeableWeight:0.###} kg for zone {rateCard.OriginZone}->{rateCard.DestinationZone}.",
                "RATE_SLAB_NOT_FOUND");

        var extraWeight = Math.Max(0m, chargeableWeight - slab.MinWeightKg);
        var baseCharge = decimal.Round(slab.BaseCharge, 2, MidpointRounding.AwayFromZero);
        var weightCharge = decimal.Round(extraWeight * slab.PerAdditionalKgCharge, 2, MidpointRounding.AwayFromZero);
        var fuelSurcharge = decimal.Round(
            (baseCharge + weightCharge) * (rateCard.FuelSurchargePercent / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var handlingFee = decimal.Round(rateCard.HandlingFee, 2, MidpointRounding.AwayFromZero);

        var codFee = 0m;
        if (paymentMode == PaymentMode.COD)
        {
            if (codAmount <= 0m)
            {
                throw new ValidationDomainException("COD amount must be greater than zero when PaymentMode is COD.");
            }

            var pctFee = decimal.Round(codAmount * (rateCard.CodFeePercent / 100m), 2, MidpointRounding.AwayFromZero);
            codFee = Math.Max(decimal.Round(rateCard.MinCodFee, 2, MidpointRounding.AwayFromZero), pctFee);
        }

        var subtotal = decimal.Round(
            baseCharge + weightCharge + fuelSurcharge + handlingFee + codFee,
            2,
            MidpointRounding.AwayFromZero);

        var taxAmount = decimal.Round(
            subtotal * (taxRatePercent / 100m),
            2,
            MidpointRounding.AwayFromZero);

        var grandTotal = decimal.Round(subtotal + taxAmount, 2, MidpointRounding.AwayFromZero);

        return new WeightAndChargeBreakdown(
            divisor,
            totalActual,
            totalVolumetric,
            chargeableWeight,
            baseCharge,
            weightCharge,
            fuelSurcharge,
            handlingFee,
            codFee,
            subtotal,
            taxRatePercent,
            taxAmount,
            grandTotal,
            unitVolumetricList);
    }
}
