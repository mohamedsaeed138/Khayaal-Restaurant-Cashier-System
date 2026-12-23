using Khayaal.Application.Features;
using System.Security.Cryptography;
using System.Text;
using Khayaal.Application;
using Khayaal.Domain;
using Khayaal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Infrastructure.Identity;

public sealed class ApprovalService(AppDbContext db, CredentialChecker credentials, SecurityAudit audit, ICurrentUser user, TimeProvider clock) : IApprovals
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    public async Task<Result<ApprovalToken>> GrantAsync(ApprovalRequest r, CancellationToken ct)
    {
        var checkedUser = await credentials.CheckAsync(r.UserName, r.Password, ct);
        if (!checkedUser.Ok) return checkedUser.Error!;
        var approver = checkedUser.Value;
        if (approver.MustChangePassword || !Permissions.For(approver.Role).Contains(r.Action)) return new Error("approval.not_allowed", ErrorKind.Forbidden);

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var target = r.Action == Permissions.BillsVoid ? ApprovalTargets.Bill(r.BillId!.Value) : ApprovalTargets.Order(r.Order!);
        var expires = clock.GetUtcNow().UtcDateTime + Lifetime;
        db.ApprovalGrants.Add(new ApprovalGrant { TokenHash = Hash(token), Action = r.Action, Target = target, ApproverId = approver.Id, RequesterId = user.Id!.Value, ExpiresAtUtc = expires });
        await audit.WriteAsync("Approve", null, approver.Id, target.StartsWith("order") ? "order" : $"bill {await db.Bills.Where(b => b.Id == r.BillId).Select(b => b.Number).FirstOrDefaultAsync(ct)}", ct);
        return new ApprovalToken(token, expires, approver.FullName);
    }

    public async Task<Result<int>> ConsumeAsync(string token, string action, string target, CancellationToken ct)
    {
        var hash = Hash(token);
        var grant = await db.ApprovalGrants.FirstOrDefaultAsync(g => g.TokenHash == hash, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (grant is null || grant.UsedAtUtc is not null || grant.ExpiresAtUtc < now || grant.RequesterId != user.Id || grant.Action != action || grant.Target != target)
            return new Error("approval.invalid", ErrorKind.Forbidden);
        grant.UsedAtUtc = now;
        user.ApprovedById = grant.ApproverId;
        return grant.ApproverId;
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
