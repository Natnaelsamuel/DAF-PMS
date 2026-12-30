using Microsoft.EntityFrameworkCore.Metadata;

namespace DafPms.Shared.Data;

internal static class OrganizationModel
{
    private const string Owner = nameof(IOrganizationOwned.OrganizationId);

    // Every exception requires review. Use exact assembly-qualified type names.
    private static readonly HashSet<string> ReviewedGlobalEntities = new(StringComparer.Ordinal);

    internal static bool IsScoped(IReadOnlyEntityType entity)
    {
        if (typeof(IOrganizationOwned).IsAssignableFrom(entity.ClrType))
        {
            return true;
        }

        if (ReviewedGlobalEntities.Contains(entity.ClrType.AssemblyQualifiedName!))
        {
            return false;
        }

        throw new InvalidOperationException(
            $"{entity.Name} must implement {nameof(IOrganizationOwned)} or be a reviewed global entity.");
    }

    internal static void Validate(IReadOnlyModel model)
    {
        foreach (var entity in model.GetEntityTypes())
        {
            var scoped = IsScoped(entity);
            if (scoped)
            {
                foreach (var index in entity.GetDeclaredIndexes().Where(index => index.IsUnique))
                {
                    RequireOrganizationFirst(entity, index.Properties);
                }

                foreach (var key in entity.GetDeclaredKeys().Where(key => !key.IsPrimaryKey()))
                {
                    RequireOrganizationFirst(entity, key.Properties);
                }
            }

            foreach (var link in entity.GetDeclaredForeignKeys())
            {
                if (!IsScoped(link.PrincipalEntityType))
                {
                    continue;
                }

                if (!scoped || link.Properties[0].Name != Owner || link.PrincipalKey.Properties[0].Name != Owner)
                {
                    throw new InvalidOperationException(
                        $"{entity.Name} must link to {link.PrincipalEntityType.Name} through {Owner} on both sides.");
                }
            }
        }
    }

    private static void RequireOrganizationFirst(IReadOnlyEntityType entity, IReadOnlyList<IReadOnlyProperty> properties)
    {
        if (properties[0].Name != Owner)
        {
            throw new InvalidOperationException($"{entity.Name} requires {Owner} first in each unique index or alternate key.");
        }
    }
}
