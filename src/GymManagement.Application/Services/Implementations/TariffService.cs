using System.Globalization;
using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

public class TariffService : ITariffService
{
    private readonly IMembershipPlanRepository _plans;
    private readonly IAuditService _audit;
    private readonly IValidator<UpdateTariffDto> _validator;

    public TariffService(IMembershipPlanRepository plans, IAuditService audit, IValidator<UpdateTariffDto> validator)
    {
        _plans = plans;
        _audit = audit;
        _validator = validator;
    }

    public async Task<List<TariffDto>> GetAllAsync(bool includeInactive) =>
        (await _plans.GetAllAsync())
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.DurationMonths)
            .Select(ToDto)
            .ToList();

    public async Task<ServiceResult<TariffDto>> UpdateAsync(MembershipType type, UpdateTariffDto dto, int actorUserId)
    {
        if (await _validator.CheckAsync<UpdateTariffDto, TariffDto>(dto) is { } invalid) return invalid;
        var plan = await _plans.GetByTypeAsync(type);
        if (plan == null) return ServiceResult<TariffDto>.NotFound("Тариф не найден.");

        await _audit.StageAsync(actorUserId, "tariff.updated", "MembershipPlan", plan.Id, string.Create(CultureInfo.InvariantCulture,
            $"{plan.Name} {plan.Price:0.##} active={plan.IsActive} -> {dto.Name.Trim()} {dto.Price:0.##} active={dto.IsActive}"));
        plan.Name = dto.Name.Trim();
        plan.Price = dto.Price;
        plan.IsActive = dto.IsActive;
        await _plans.SaveChangesAsync();
        return ServiceResult<TariffDto>.Success(ToDto(plan));
    }

    private static TariffDto ToDto(MembershipPlan p) => new(p.Type.ToString(), p.Name, p.DurationMonths, p.Price, p.IsActive);
}
