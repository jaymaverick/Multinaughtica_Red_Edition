using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Merges the children that a parent lists more than once under one id into one object. Nothing is deleted: the children of every copy end up under the kept copy.
/// </summary>
/// <remarks>
///     <para>
///         How it happens: a client builds the entity of a new vehicle with <c>VehicleChildEntityHelper.PopulateChildren</c>, which made one <see cref="PathBasedChildEntity" /> per matching
///         component and not per game object. A part of a Cyclops that carries two of the synced components came out twice, with the same id and path. The server registered the last copy
///         (that is where the items of a locker go from then on) and the vehicle kept listing both, in the save too. Every Cyclops that was built or spawned has 8 such parts (the world "Test"
///         and the world "debianm" of 2026-12-13, Cyclops 71927226, <c>[WorldAudit] duplicate ids: 8</c>).
///     </para>
///     <para>
///         Why it matters: the copy that is not registered keeps what was put under it before the server switched to the other (a battery or a locker's items) and goes on being saved and
///         sent to every joining player, so a removed battery or item can come back after a restart, and changes go to one copy while the client gets both.
///     </para>
/// </remarks>
internal static class DoubledChildRepair
{
    /// <summary>
    ///     Merges the doubled children of <paramref name="parent" /> and, below the kept children, of their own children.
    /// </summary>
    /// <param name="parent">The entity whose child list is checked.</param>
    /// <param name="registered">The object the registry holds under an id, null when it holds none: that object is kept, so that what refers to it stays valid.</param>
    /// <returns>The number of copies that were merged into another copy and taken out of a child list.</returns>
    internal static int Merge(Entity parent, Func<NitroxId, Entity?> registered)
    {
        int merged = 0;
        List<Entity> children = parent.ChildEntities;
        if (children == null || children.Count == 0)
        {
            return 0;
        }

        Dictionary<NitroxId, List<Entity>> byId = [];
        List<NitroxId> doubledIds = [];
        foreach (Entity child in children)
        {
            if (!byId.TryGetValue(child.Id, out List<Entity>? copies))
            {
                byId[child.Id] = copies = [];
            }
            if (copies.Exists(copy => ReferenceEquals(copy, child)))
            {
                // The same object listed twice: one listing is enough
                merged++;
                continue;
            }
            copies.Add(child);
            if (copies.Count == 2)
            {
                doubledIds.Add(child.Id);
            }
        }

        if (doubledIds.Count > 0 || merged > 0)
        {
            HashSet<Entity> dropped = new(ReferenceEqualityComparer.Instance);
            foreach (NitroxId id in doubledIds)
            {
                List<Entity> copies = byId[id];
                Entity keep = ChooseKept(copies, registered(id));
                foreach (Entity copy in copies)
                {
                    if (!ReferenceEquals(copy, keep))
                    {
                        MoveChildren(copy, keep);
                        dropped.Add(copy);
                        merged++;
                    }
                }
            }

            // Keeps the first listing of each kept object, in the order of the list
            HashSet<Entity> listed = new(ReferenceEqualityComparer.Instance);
            children.RemoveAll(child => dropped.Contains(child) || !listed.Add(child));
        }

        foreach (Entity child in children)
        {
            merged += Merge(child, registered);
        }
        return merged;
    }

    /// <summary>
    ///     The copy that the registry holds, else the one with the most children (it holds the contents), else the last one (the server registered the last one it got).
    /// </summary>
    internal static Entity ChooseKept(List<Entity> copies, Entity? registered)
    {
        foreach (Entity copy in copies)
        {
            if (ReferenceEquals(copy, registered))
            {
                return copy;
            }
        }

        Entity keep = copies[^1];
        foreach (Entity copy in copies)
        {
            if ((copy.ChildEntities?.Count ?? 0) > (keep.ChildEntities?.Count ?? 0))
            {
                keep = copy;
            }
        }
        return keep;
    }

    /// <summary>
    ///     Puts the children of <paramref name="from" /> under <paramref name="to" />. A child whose id <paramref name="to" /> already lists is merged into that one (the list must not get a doubled
    ///     id again); <see cref="Merge" /> handles what this leaves doubled further down.
    /// </summary>
    private static void MoveChildren(Entity from, Entity to)
    {
        if (from.ChildEntities == null)
        {
            return;
        }
        to.ChildEntities ??= [];
        foreach (Entity child in from.ChildEntities)
        {
            if (to.ChildEntities.Exists(existing => ReferenceEquals(existing, child)))
            {
                continue;
            }

            Entity? sameId = to.ChildEntities.Find(existing => existing.Id.Equals(child.Id));
            if (sameId != null)
            {
                MoveChildren(child, sameId);
                continue;
            }

            child.ParentId = to.Id;
            if (child is WorldEntity { Transform: not null } worldChild && to is WorldEntity { Transform: not null } worldParent)
            {
                worldChild.Transform.SetParent(worldParent.Transform, false);
            }
            to.ChildEntities.Add(child);
        }
        from.ChildEntities.Clear();
    }
}
