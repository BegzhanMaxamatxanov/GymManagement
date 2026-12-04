using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class SpecializationService : ISpecializationService
{
    private const int MinLength = 2;
    private const int MaxLength = 100;

    private readonly ISpecializationRepository _specializations;
    private readonly IAuditService _audit;

    public SpecializationService(ISpecializationRepository specializations, IAuditService audit)
    {
        _specializations = specializations;
        _audit = audit;
    }

    public async Task<List<SpecializationDto>> GetAllAsync() =>
        (await _specializations.GetAllAsync()).Select(ToDto).ToList();

    public async Task<ServiceResult<SpecializationDto>> CreateAsync(CreateSpecializationDto dto, int actorUserId)
    {
        var name = (dto.Name ?? string.Empty).Trim();
        if (name.Length is < MinLength or > MaxLength)
        {
            return ServiceResult<SpecializationDto>.Failure($"Название должно содержать от {MinLength} до {MaxLength} символов.");
        }
        if (await _specializations.FindByNameAsync(name) != null)
        {
            return ServiceResult<SpecializationDto>.Conflict("Такая специализация уже есть в списке.");
        }

        var entry = new Specialization { Name = name };
        await _specializations.AddAsync(entry);
        await _specializations.SaveChangesAsync();
        await _audit.StageAsync(actorUserId, "specialization.created", "Specialization", entry.Id, entry.Name);
        await _specializations.SaveChangesAsync();
        return ServiceResult<SpecializationDto>.Success(ToDto(entry), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult> DeleteAsync(int id, int actorUserId)
    {
        var entry = await _specializations.GetByIdAsync(id);
        if (entry == null) return ServiceResult.Failure("Специализация не найдена.", StatusCodes.Status404NotFound);

        _specializations.Remove(entry);
        await _audit.StageAsync(actorUserId, "specialization.deleted", "Specialization", entry.Id, entry.Name);
        await _specializations.SaveChangesAsync();
        return ServiceResult.Ok("Специализация удалена из списка. У тренеров, которые её выбрали, она сохранится.");
    }

    public async Task<string?> ResolveAsync(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : (await _specializations.FindByNameAsync(name))?.Name;

    private static SpecializationDto ToDto(Specialization s) => new(s.Id, s.Name);
}
