using GymManagementApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GymManagementApi;

/// <summary>What the startup seeding is allowed to create.</summary>
/// <param name="DemoData">Demo accounts with published passwords; never enable on a public deployment.</param>
/// <param name="AdminEmail">First administrator to create when the club has none.</param>
/// <param name="AdminPassword">Password of that administrator.</param>
/// <param name="Today">Current date in the club's time zone.</param>
public sealed record SeedOptions(bool DemoData, string? AdminEmail, string? AdminPassword, DateOnly Today);

public static class DataSeeder
{
    private const int MinBootstrapPasswordLength = 12;
    private static readonly string[] PublishedDemoPasswords = { "Admin123!", "Trainer123!", "User123!" };

    /// <summary>Idempotently brings reference data (and, if allowed, demo data) into the database.</summary>
    /// <exception cref="InvalidOperationException">The bootstrap administrator settings are unusable.</exception>
    public static async Task SeedAsync(AppDbContext db, SeedOptions options, ILogger logger)
    {
        await SeedTariffsAsync(db);
        await SeedExercisesAsync(db, logger);

        if (options.DemoData)
        {
            await SeedDemoAsync(db, options.Today, logger);
        }
        else
        {
            await DisableDemoCredentialsAsync(db, logger);
        }

        await BootstrapAdminAsync(db, options, logger);
    }

    private static async Task SeedTariffsAsync(AppDbContext db)
    {
        if (await db.MembershipPlans.AnyAsync()) return;
        db.MembershipPlans.AddRange(
            new MembershipPlan { Type = MembershipType.Monthly, Name = "STARTER", DurationMonths = 1, Price = 49m },
            new MembershipPlan { Type = MembershipType.Quarterly, Name = "APEX PRO", DurationMonths = 3, Price = 89m },
            new MembershipPlan { Type = MembershipType.Yearly, Name = "ELITE", DurationMonths = 12, Price = 149m });
        await db.SaveChangesAsync();
    }

    private static async Task SeedExercisesAsync(AppDbContext db, ILogger logger)
    {
        if (await db.Exercises.CountAsync() >= 10) return;
        var existing = (await db.Exercises.Select(e => e.Name.ToLower()).ToListAsync()).ToHashSet();
        db.Exercises.AddRange(BuildDefaultExerciseCatalog().Where(e => !existing.Contains(e.Name.ToLowerInvariant())));
        await db.SaveChangesAsync();
        logger.LogInformation("Exercise catalog seeded.");
    }

    private static async Task SeedDemoAsync(AppDbContext db, DateOnly today, ILogger logger)
    {
        if (await db.Users.AnyAsync()) return;
        logger.LogWarning("Seeding DEMO accounts with published passwords. Never do this on a public deployment.");

        var admin = DemoUser("Admin User", "admin@gym.com", "+77001000001", "Admin123!", UserRole.Admin);
        var mike = DemoUser("Mike Trainer", "trainer@gym.com", "+77001000002", "Trainer123!", UserRole.Trainer);
        var viktor = DemoUser("Viktor Stone", "viktor@gym.com", null, "Trainer123!", UserRole.Trainer);
        var john = DemoUser("John Member", "user@gym.com", "+77001000003", "User123!", UserRole.User);
        db.Users.AddRange(admin, mike, viktor, john);
        await db.SaveChangesAsync();

        var mikeCard = new Trainer { Name = mike.Name, UserId = mike.Id, Specialization = "Strength & Conditioning", ExperienceYears = 5 };
        var viktorCard = new Trainer { Name = viktor.Name, UserId = viktor.Id, Specialization = "Cardio & HYROX", ExperienceYears = 4 };
        db.Trainers.AddRange(mikeCard, viktorCard);
        await db.SaveChangesAsync();

        var names = new[] { "Bench Press", "Barbell Squat", "Pull-Up" };
        var exercises = await db.Exercises.Where(e => names.Contains(e.Name)).OrderBy(e => e.Id).ToListAsync();
        var plan = new WorkoutPlan
        {
            Name = "Full Body Starter",
            Description = "Базовая программа тренировок на все группы мышц для начинающих.",
            TrainerId = mikeCard.Id,
            WorkoutExercises = exercises.Select(e => new WorkoutExercise { ExerciseId = e.Id, Sets = 3, Repetitions = 8 }).ToList()
        };
        db.WorkoutPlans.Add(plan);

        var pass = new Membership
        {
            UserId = john.Id,
            StartDate = DateTime.UtcNow.AddDays(-5),
            EndDate = DateTime.UtcNow.AddDays(25),
            Type = MembershipType.Monthly,
            Status = MembershipStatus.Active,
            PricePaid = 49m
        };
        db.Memberships.Add(pass);
        await db.SaveChangesAsync();

        db.Payments.Add(new Payment
        {
            UserId = john.Id,
            MembershipId = pass.Id,
            Amount = 49m,
            Method = PaymentMethod.Reception,
            Description = "STARTER, 1 мес.",
            ActorUserId = admin.Id,
            CreatedAt = pass.StartDate
        });
        db.WorkoutPlanAssignments.Add(new WorkoutPlanAssignment { WorkoutPlanId = plan.Id, UserId = john.Id, AssignedByUserId = mike.Id });
        db.CheckIns.Add(new CheckIn
        {
            UserId = john.Id,
            CheckInTime = DateTime.UtcNow.AddHours(-2),
            Status = CheckInStatus.Granted,
            Notes = "Вход по абонементу (Monthly)"
        });
        db.SessionBookings.AddRange(
            DemoBooking(john.Id, mikeCard.Id, today.AddDays(1), 11, BookingStatus.Confirmed, "Персональная силовая тренировка"),
            DemoBooking(john.Id, viktorCard.Id, today.AddDays(2), 16, BookingStatus.Pending, "Олимпийская тяга и техника приседа"));
        db.StaffInvites.Add(new StaffInvite
        {
            Code = "APEX-COACH-2026",
            Role = UserRole.Trainer,
            Note = "Демо-инвайт для регистрации тренеров",
            MaxUses = 25,
            CreatedByUserId = admin.Id,
            CreatedByName = admin.Name,
            ExpiresAt = DateTime.UtcNow.AddYears(1)
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Blocks accounts that still use a password published in this repository and revokes demo invites.</summary>
    private static async Task DisableDemoCredentialsAsync(AppDbContext db, ILogger logger)
    {
        var suspects = await db.Users.Where(u => u.Email.ToLower().EndsWith("@gym.com") && !u.IsBlocked).ToListAsync();
        foreach (var user in suspects)
        {
            if (user.PasswordHash.Length == 0 || !PublishedDemoPasswords.Any(p => BCrypt.Net.BCrypt.Verify(p, user.PasswordHash))) continue;
            user.IsBlocked = true;
            user.RevokeTokens();
            logger.LogWarning("Blocked account {UserId} ({Email}): it still uses a published demo password.", user.Id, user.Email);
        }

        var invites = await db.StaffInvites.Where(i => i.IsActive && i.Code.StartsWith("APEX-")).ToListAsync();
        foreach (var invite in invites)
        {
            invite.IsActive = false;
            logger.LogWarning("Deactivated published demo invite {InviteId}.", invite.Id);
        }

        await db.SaveChangesAsync();
    }

    private static async Task BootstrapAdminAsync(AppDbContext db, SeedOptions options, ILogger logger)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin && !u.IsBlocked && u.DeletedAt == null)) return;

        var email = options.AdminEmail?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(options.AdminPassword))
        {
            logger.LogWarning("The club has no active administrator. Set Bootstrap:AdminEmail and Bootstrap:AdminPassword.");
            return;
        }
        if (options.AdminPassword.Length < MinBootstrapPasswordLength || PublishedDemoPasswords.Contains(options.AdminPassword))
        {
            throw new InvalidOperationException($"Bootstrap:AdminPassword must be a unique password of at least {MinBootstrapPasswordLength} characters.");
        }
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
        {
            throw new InvalidOperationException("Bootstrap:AdminEmail belongs to an existing account; choose another address.");
        }

        db.Users.Add(new User
        {
            Name = "Администратор",
            Email = email,
            IsEmailVerified = true,
            IsRegistrationCompleted = true,
            // Off so that the first sign-in works before e-mail delivery is verified.
            TwoFactorEnabled = false,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(options.AdminPassword),
            Role = UserRole.Admin
        });
        await db.SaveChangesAsync();
        logger.LogWarning("Bootstrap administrator created. Enable two-factor sign-in in the profile and remove Bootstrap:AdminPassword.");
    }

    private static User DemoUser(string name, string email, string? phone, string password, UserRole role) => new()
    {
        Name = name,
        Email = email,
        PhoneNumber = phone,
        IsPhoneVerified = phone != null,
        IsEmailVerified = true,
        IsRegistrationCompleted = true,
        TwoFactorEnabled = false,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        Role = role,
        TrainerApprovalStatus = role == UserRole.Trainer ? TrainerApprovalStatus.Approved : TrainerApprovalStatus.None
    };

    private static SessionBooking DemoBooking(int userId, int trainerId, DateOnly date, int hour, BookingStatus status, string notes) => new()
    {
        UserId = userId,
        TrainerId = trainerId,
        SessionDate = date,
        TimeSlot = new TimeOnly(hour, 0),
        Status = status,
        Notes = notes
    };

    private static List<Exercise> BuildDefaultExerciseCatalog() =>
    [
        // CHEST (9 exercises)
        new() { Name = "Bench Press", Description = "Классический жим штанги лежа на горизонтальной скамье для развития грудных мышц.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=rT7DgCr-3pg" },
        new() { Name = "Incline Bench Press", Description = "Жим штанги на наклонной скамье (30-45 градусов) с акцентом на верхнюю часть грудных мышц.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=SrqOu55lrYU" },
        new() { Name = "Decline Bench Press", Description = "Жим штанги на скамье с обратным наклоном с акцентом на нижнюю часть грудных мышц.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=LfyQBUKR8SE" },
        new() { Name = "Dumbbell Bench Press", Description = "Жим гантелей лежа с расширенной амплитудой движения и независимой стабилизацией рук.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=VmB1G1K7v94" },
        new() { Name = "Incline Dumbbell Press", Description = "Жим гантелей на наклонной скамье для максимальной гипертрофии верхнего пучка груди.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=8iPEnn-ltC8" },
        new() { Name = "Dumbbell Fly", Description = "Изолированное разведение гантелей лежа для растяжения и пампинга грудных мышц.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=eozdVDA78K0" },
        new() { Name = "Cable Crossover", Description = "Сведение рук в кроссовере на блоках с постоянным мышечным натяжением по всей траектории.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=taI4XduLpTk" },
        new() { Name = "Push-Up", Description = "Базовые классические отжимания от пола с собственным весом тела для груди и трицепса.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=IODxDxX7oi4" },
        new() { Name = "Chest Dips", Description = "Отжимания на брусьях с наклоном корпуса вперед для мощной проработки низа груди.", MuscleGroup = "Chest", VideoUrl = "https://www.youtube.com/watch?v=2z8JmcrW-As" },

        // BACK (9 exercises)
        new() { Name = "Pull-Up", Description = "Подтягивания на перекладине широким хватом для ширины широчайших мышц спины.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=eGo4IYlbE5g" },
        new() { Name = "Chin-Up", Description = "Подтягивания обратным хватом с мощным вовлечением широчайших и бицепсов.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=brhRXlOhsAM" },
        new() { Name = "Lat Pulldown", Description = "Тяга верхнего вертикального блока к груди с контролируемым сведением лопаток.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=CAwf7n6Luuc" },
        new() { Name = "Barbell Row", Description = "Тяга штанги в наклоне для толщины спины, ромбовидных мышц и широчайших.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=FWJR5Ve8gkQ" },
        new() { Name = "Dumbbell Row", Description = "Тяга одной гантели к поясу с упором в скамью для устранения мышечного дисбаланса.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=pYcpY20QaE8" },
        new() { Name = "Seated Cable Row", Description = "Горизонтальная тяга блока к поясу сидя для средней части спины и плотности широчайших.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=GZbfZ033f74" },
        new() { Name = "T-Bar Row", Description = "Тяга Т-образного грифа для максимальной перегрузки центра спины и трапеций.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=j3Igk5nyZE4" },
        new() { Name = "Face Pull", Description = "Тяга каната на блоке к лицу для здоровья плечевых суставов и задних дельт.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=rep-qVOkqgk" },
        new() { Name = "Straight-Arm Pulldown", Description = "Пуловер на верхнем блоке прямыми руками для изоляции широчайших мышц.", MuscleGroup = "Back", VideoUrl = "https://www.youtube.com/watch?v=G3Z7Fcx_0_g" },

        // LEGS (10 exercises)
        new() { Name = "Barbell Squat", Description = "Базовые приседания со штангой на плечах для силы и массы ног.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=bEv6CCg2BC8" },
        new() { Name = "Front Squat", Description = "Фронтальные приседания со штангой на груди с акцентом на квадрицепсы и вертикальный корпус.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=uYumuL_G_V0" },
        new() { Name = "Goblet Squat", Description = "Кубковые приседания с гантелью или гирей у груди для оттачивания мобильности и глубины.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=MeIiIdhvXT4" },
        new() { Name = "Leg Press", Description = "Жим ногами в платформенном тренажере для тяжелой нагрузки на квадрицепсы без осевой нагрузки.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=IZxyjW7MPJQ" },
        new() { Name = "Bulgarian Split Squat", Description = "Болгарские сплит-приседания с опорной ногой на скамье для ягодиц и квадрицепсов.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=2C-uNgKwPLE" },
        new() { Name = "Walking Lunges", Description = "Шагающие выпады с гантелями для гипертрофии квадрицепсов, ягодиц и динамического баланса.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=L8fvypPrzzs" },
        new() { Name = "Romanian Deadlift", Description = "Румынская становая тяга на прямых ногах для растяжения бицепса бедра и ягодиц.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=JCXUYuzwNrM" },
        new() { Name = "Leg Curl", Description = "Сгибание ног лежа в тренажере для акцентированной изоляции бицепсов бедер.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=1Tq3QdYUuHs" },
        new() { Name = "Leg Extension", Description = "Разгибание ног сидя в тренажере для детализации прямой и латеральной головок квадрицепса.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=YyvSfVjQeL0" },
        new() { Name = "Calf Raise", Description = "Подъемы на носки стоя со штангой или в тренажере для развития икроножных мышц.", MuscleGroup = "Legs", VideoUrl = "https://www.youtube.com/watch?v=-M4-G8p8fmc" },

        // SHOULDERS (7 exercises)
        new() { Name = "Overhead Press", Description = "Армейский жим штанги стоя для развития дельтовидных мышц плеч.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=2yjwXTZQDDI" },
        new() { Name = "Dumbbell Shoulder Press", Description = "Жим гантелей сидя для передних и средних пучков дельтовидных мышц.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=qEwKCR5JCog" },
        new() { Name = "Arnold Press", Description = "Жим Арнольда с разворотом кистей во время амплитуды для полной активации всех пучков дельт.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=6Z15_WdXmVw" },
        new() { Name = "Lateral Raise", Description = "Махи гантелями через стороны для взрывного роста ширины средних дельт.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=3VcKaXpzqRo" },
        new() { Name = "Front Raise", Description = "Подъем гантелей перед собой для прицельного развития передней дельтовидной мышцы.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=-t7fuZ0KhDA" },
        new() { Name = "Rear Delt Fly", Description = "Разведение гантелей в наклоне для задних дельт и осанки плечевого пояса.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=0G2_XV7slIg" },
        new() { Name = "Upright Row", Description = "Тяга штанги или троса к подбородку для средних дельт и верха трапеций.", MuscleGroup = "Shoulders", VideoUrl = "https://www.youtube.com/watch?v=amCU-ziHITM" },

        // ARMS (8 exercises)
        new() { Name = "Barbell Curl", Description = "Подъем штанги на бицепс стоя — классический золотой стандарт силы рук.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=kwG2ipFRgfo" },
        new() { Name = "Dumbbell Curl", Description = "Поочередный подъем гантелей с супинацией кисти для пика бицепса.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=ykJmrZ5v0Oo" },
        new() { Name = "Hammer Curl", Description = "Сгибания «Молот» с нейтральным хватом для брахиалиса и предплечий.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=zC3nLlEvin4" },
        new() { Name = "Preacher Curl", Description = "Сгибания рук на скамье Скотта, исключающие читинг и фиксирующие локти.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=fIWP-FRFNU0" },
        new() { Name = "Tricep Pushdown", Description = "Разгибание на трицепс на верхнем блоке с канатной или прямой рукоятью.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=2-LAMcpzODU" },
        new() { Name = "Overhead Tricep Extension", Description = "Французский жим гантели из-за головы сидя для растяжения длинной головки трицепса.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=_gsUck-7M74" },
        new() { Name = "Skull Crushers", Description = "Французский жим лежа с EZ-грифом ко лбу для максимального объема трицепса.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=d_KZxkY_0cM" },
        new() { Name = "Close-Grip Bench Press", Description = "Жим штанги лежа узким хватом — базовое многосуставное упражнение для трицепсов.", MuscleGroup = "Arms", VideoUrl = "https://www.youtube.com/watch?v=nEF0bv2FW94" },

        // CORE (8 exercises)
        new() { Name = "Plank", Description = "Изометрическая планка на предплечьях для укрепления глубоких мышц кора и поперечной мышцы.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=pSHjTRCQxIw" },
        new() { Name = "Side Plank", Description = "Боковая планка с опорой на одно предплечье для косых мышц живота и стабилизаторов таза.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=K2VljzCC16g" },
        new() { Name = "Crunch", Description = "Классические скручивания на коврике с округлением спины для прямого пресса.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=Xyd_fa5zoEU" },
        new() { Name = "Bicycle Crunch", Description = "Динамические скручивания «велосипед» с диагональным касанием локтем колена.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=9FGilxCbdz8" },
        new() { Name = "Leg Raise", Description = "Подъем прямых ног лежа на полу для нижней части брюшного пресса.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=JB2oyawG9KI" },
        new() { Name = "Hanging Leg Raise", Description = "Подъем ног в висе на турнике — продвинутое упражнение для мощного пресса.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=Pr1ieGZ5atk" },
        new() { Name = "Russian Twist", Description = "Русские скручивания сидя с отрывом стоп для ротационной силы кора.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=wkD8rjkodUI" },
        new() { Name = "Mountain Climber", Description = "Упражнение «Скалолаз» в упоре лежа — укрепляет кор и дает высокий кардио-отклик.", MuscleGroup = "Core", VideoUrl = "https://www.youtube.com/watch?v=nmwgirgXLYM" },

        // CARDIO / FULL BODY (5 exercises)
        new() { Name = "Jumping Jacks", Description = "Прыжки с разведением рук и ног для активной разминки и сжигания калорий.", MuscleGroup = "Cardio", VideoUrl = "https://www.youtube.com/watch?v=c4DAnQ6DtF8" },
        new() { Name = "Burpees", Description = "Бёрпи — функциональный комплекс из падения в упор, отжимания и выпрыгивания вверх.", MuscleGroup = "Cardio", VideoUrl = "https://www.youtube.com/watch?v=dZgVxmf6jkA" },
        new() { Name = "High Knees", Description = "Бег на месте с высоким подниманием коленей для ускорения ЧСС и кардио-выносливости.", MuscleGroup = "Cardio", VideoUrl = "https://www.youtube.com/watch?v=oDdkytliOqE" },
        new() { Name = "Box Jump", Description = "Плиометрические запрыгивания на тумбу для взрывной силы ног и координации.", MuscleGroup = "Cardio", VideoUrl = "https://www.youtube.com/watch?v=52r_Ul5k03g" },
        new() { Name = "Bodyweight Squat", Description = "Приседания с весом собственного тела в динамическом темпе для выносливости и тонуса.", MuscleGroup = "Cardio", VideoUrl = "https://www.youtube.com/watch?v=aclHkVaku9U" }
    ];
}
