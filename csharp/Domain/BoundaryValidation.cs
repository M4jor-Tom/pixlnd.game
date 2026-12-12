using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain;

internal static class BoundaryValidation
{
    internal static IReadOnlyList<string> Check(Catalog catalog, object model)
    {
        switch (model)
        {
            case CharacterState hero: return SaveValidation.Character(catalog, hero);
            case PortableCharacterSave hero: return SaveValidation.Portable(catalog, hero);
            case ExpeditionCheckpoint checkpoint: return SaveValidation.Checkpoint(catalog, checkpoint);
            case ExpeditionInnProposal proposal:
                var errors = new List<string>();
                if (!proposal.Members.Contains(proposal.Initiator)) errors.Add("expedition-inn-proposal.initiator: not a member");
                if (proposal.Accepted.Except(proposal.Members, StringComparer.Ordinal).Any())
                    errors.Add("expedition-inn-proposal.accepted: consent from a nonmember");
                return errors;
            case DepositHarvest harvest:
                var deposit = catalog.Get<DepositsSource>("deposits").Entries.FirstOrDefault(e => e.Key == harvest.Deposit);
                return deposit is null || harvest.Resource.ValueKind != JsonValueKind.String
                    || deposit.Value.Yields.GetString() != harvest.Resource.GetString()
                    ? ["deposit-harvest.resource: yield does not match the deposit definition"] : [];
            default: return [];
        }
    }
}
