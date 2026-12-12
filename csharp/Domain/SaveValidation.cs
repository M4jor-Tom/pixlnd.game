using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain;

/// <summary>Portable ownership, equipment and checkpoint reference integrity; no file IO or world simulation.</summary>
internal static class SaveValidation
{
    internal static IReadOnlyList<string> Character(Catalog catalog, CharacterState hero, string path = "character-state")
    {
        var errors = new List<string>();
        var specs = catalog.Get<SpecializationsSource>("specializations").Entries.ToDictionary(e => e.Key, e => e.Value);
        if (!specs.TryGetValue(hero.Spec, out var spec) || spec.Class != hero.ClassId)
            errors.Add($"{path}.spec: specialization does not belong to class");
        var weapons = catalog.Get<WeaponTypesSource>("weapon-types").Entries.ToDictionary(e => e.Key, e => e.Value);
        var materials = catalog.Get<MaterialsSource>("materials").Entries.ToDictionary(e => e.Key, e => e.Value);
        var classes = catalog.Get<ClassesSource>("classes").Entries.ToDictionary(e => e.Key, e => e.Value);
        var slots = catalog.Get<EquipmentSlotsSource>("equipment-slots").Slots.ToDictionary(e => e.Id);
        var consumables = catalog.Get<ConsumablesSource>("consumables").Entries.Select(e => e.Key).ToHashSet();
        var ingredients = catalog.Get<IngredientsSource>("ingredients").Entries.Select(e => e.Key).ToHashSet();
        var foods = catalog.Get<PetFoodSource>("pet-food").Foods.Entries.Select(e => e.Key).ToHashSet();
        foreach (var (item, at) in hero.Bag.Select((item, i) => (item, $"{path}.bag[{i}]"))
            .Concat(hero.Equipment.Select(e => (e.Value.Item, $"{path}.equipment[{e.Key}].item"))))
        {
            if (item.Material.Length > 0 && !materials.ContainsKey(item.Material)) errors.Add($"{at}.material: unknown material");
            if (item.Type == "weapon")
            {
                if (!weapons.TryGetValue(item.Subtype, out var weapon)) errors.Add($"{at}.subtype: unknown weapon");
                else if (weapon.CubeCapacity.Value is JsonElement capacity && capacity.ValueKind == JsonValueKind.Number
                    && item.UpgradeCount > capacity.GetInt32()) errors.Add($"{at}.upgrade_count: exceeds weapon capacity");
            }
            else if (item.Type == "consumable" && !consumables.Contains(item.Subtype)
                || item.Type == "ingredient" && !ingredients.Contains(item.Subtype)
                || item.Type == "pet-food" && !foods.Contains(item.Subtype)) errors.Add($"{at}.subtype: unknown kind-specific item ID");
        }
        foreach (var (slotId, entry) in hero.Equipment)
        {
            var item = entry.Item;
            if (entry.Slot != slotId || !slots.TryGetValue(slotId, out var slot) || !slot.Accepts.Contains(item.Type))
                errors.Add($"{path}.equipment[{slotId}]: illegal slot/item or key/body mismatch");
            if (item.Type == "weapon" && weapons.TryGetValue(item.Subtype, out var weapon))
            {
                if (weapon.Class.Value is JsonElement owner && owner.ValueKind == JsonValueKind.String
                    && owner.GetString() != "any" && owner.GetString() != hero.ClassId) errors.Add($"{path}.equipment[{slotId}]: wrong weapon class");
                if (slotId == "main-hand" && weapon.Hands.Value == SourceHands.Offhand
                    || slotId == "off-hand" && weapon.Hands.Value == SourceHands.Number2h)
                    errors.Add($"{path}.equipment[{slotId}]: illegal handedness");
            }
            else if (item.Type is "chest-armor" or "gloves" or "boots" or "shoulder-armor"
                && (!classes.TryGetValue(hero.ClassId, out var characterClass) || characterClass.ArmorMaterial != item.Material))
                errors.Add($"{path}.equipment[{slotId}]: wrong armor class");
        }
        if (hero.Equipment.TryGetValue("main-hand", out var main) && main.Item.Type == "weapon"
            && weapons.TryGetValue(main.Item.Subtype, out var mainWeapon) && mainWeapon.Hands.Value == SourceHands.Number2h
            && hero.Equipment.ContainsKey("off-hand")) errors.Add($"{path}.equipment: two-handed weapon conflicts with off-hand");
        return errors;
    }

    internal static IReadOnlyList<string> Portable(Catalog catalog, PortableCharacterSave hero, string path = "portable-character-save")
    {
        var errors = Character(catalog, hero.State, path + ".state").ToList();
        if (!catalog.Get<RacesSource>("races").Entries.Any(e => e.Key == hero.Race && e.Value.Playable))
            errors.Add($"{path}.race: not a playable race");
        var petIds = Unique(hero.Pets.Select(p => p.Id), path + ".pets", errors);
        Unique(hero.Pets.Select(p => p.Cage.Id), path + ".pets.cage", errors);
        Unique(hero.Artifacts.Select(p => p.Id), path + ".artifacts", errors);
        var origins = Unique(hero.ArtifactOriginRealms.Select(r => r.Id), path + ".artifact-origin-realms", errors);
        foreach (var artifact in hero.Artifacts)
            if (!origins.Contains(artifact.OriginRealm)) errors.Add($"{path}.artifacts: missing portable origin realm {artifact.OriginRealm}");
        if (hero.ActivePet.Value is string active && !petIds.Contains(active)) errors.Add($"{path}.active-pet: not an owned pet");
        foreach (var pet in hero.Pets)
            if (pet.Cage.Pet != pet.Id) errors.Add($"{path}.pets[{pet.Id}].cage.pet: wrong contained pet");
        // Concrete named source recipes only; family/generator labels are not fabricated recipe identities.
        var recipes = catalog.Get<RecipesSource>("recipes").Refining.Entries.Select(e => e.Key).ToHashSet();
        recipes.UnionWith(catalog.Get<ConsumablesSource>("consumables").Entries.Where(e => e.Value.Recipe.IsPresent).Select(e => e.Key));
        foreach (var recipe in hero.KnownRecipes)
            if (!recipes.Contains(recipe)) errors.Add($"{path}.known-recipes: unresolved concrete recipe {recipe}");
        return errors;
    }

    internal static IReadOnlyList<string> Checkpoint(Catalog catalog, ExpeditionCheckpoint checkpoint)
    {
        var errors = new List<string>();
        var world = checkpoint.World;
        var heroes = Unique(checkpoint.Residents.Select(h => h.State.Id), "expedition-checkpoint.residents", errors);
        var personal = Unique(checkpoint.PersonalWorlds.Select(p => p.Character), "expedition-checkpoint.personal-worlds", errors);
        var sources = Unique(checkpoint.PermanentSources.Select(s => s.Key), "expedition-checkpoint.permanent-sources", errors);
        var realms = Unique(checkpoint.Realms.Select(r => r.Id), "expedition-checkpoint.realms", errors);
        var travelIds = Unique(checkpoint.TravelPoints.Select(p => p.Id), "expedition-checkpoint.travel-points", errors);
        if (!heroes.SetEquals(personal) || !heroes.SetEquals(world.Characters.Keys)) errors.Add("expedition-checkpoint: partial resident/location/personal graph");
        foreach (var hero in checkpoint.Residents) errors.AddRange(Portable(catalog, hero, $"residents[{hero.State.Id}]"));
        foreach (var source in checkpoint.PermanentSources)
            if (!world.Lands.ContainsKey(source.Land)) errors.Add($"permanent-sources[{source.Key}].land: missing land");
        foreach (var realm in checkpoint.Realms)
            foreach (var land in realm.Lands)
                if (!world.Lands.ContainsKey(land)) errors.Add($"realms[{realm.Id}].lands: missing land {land}");
        foreach (var point in checkpoint.TravelPoints)
            if (!world.Lands.ContainsKey(point.Land)) errors.Add($"travel-points[{point.Id}].land: missing land");
        Unique(checkpoint.Improvements.Select(i => i.Source), "expedition-checkpoint.improvements", errors);
        foreach (var improvement in checkpoint.Improvements)
            if (!world.Sites.ContainsKey(improvement.Source)) errors.Add($"improvements[{improvement.Source}].source: missing site");
        foreach (var record in checkpoint.PersonalWorlds)
        {
            var path = $"personal-worlds[{record.Character}]";
            if (record.World != world.WorldId || record.Location.Character != record.Character)
                errors.Add($"{path}: world/hero ownership mismatch");
            if (!world.Characters.TryGetValue(record.Character, out var location)
                || !location.Position.SequenceEqual(record.Location.Position) || !location.Respawn.SequenceEqual(record.Location.Respawn))
                errors.Add($"{path}.location: inconsistent shared location record");
            foreach (var land in record.DiscoveredLands)
                if (!world.Lands.ContainsKey(land)) errors.Add($"{path}.discovered-lands: missing land {land}");
            foreach (var (ids, kind) in new[] { (record.DiscoveredPortals, ExpeditionTravelKind.Portal),
                (record.DiscoveredShrines, ExpeditionTravelKind.Shrine), (record.DiscoveredFlightPoints, ExpeditionTravelKind.FlightPoint) })
                foreach (var id in ids)
                    if (!travelIds.Contains(id) || !checkpoint.TravelPoints.Any(p => p.Id == id && p.Kind == kind))
                        errors.Add($"{path}: unknown or wrong-kind travel point {id}");
            Unique(record.Lore.Select(l => l.Realm), path + ".lore", errors);
            foreach (var lore in record.Lore)
                if (!realms.Contains(lore.Realm)) errors.Add($"{path}.lore: unknown realm {lore.Realm}");
            Unique(record.Claims.Select(c => c.SourceKind + "/" + c.SourceKey), path + ".claims", errors);
            foreach (var claim in record.Claims)
                if (claim.Character != record.Character || claim.World != world.WorldId || !sources.Contains(claim.SourceKey)
                    || !checkpoint.PermanentSources.Any(s => s.Key == claim.SourceKey && s.Kind == claim.SourceKind))
                    errors.Add($"{path}.claims: missing source, wrong kind or world/hero ownership mismatch");
        }
        foreach (var mob in world.Mobs.Values.Select(e => e.Value).Concat(world.Sites.Values.SelectMany(s => s.Mobs.Values.Select(e => e.Value))))
        {
            foreach (var hero in mob.Combat.Threat.Keys.Concat(mob.Combat.Order.Keys).Concat(mob.Combat.Provoked.Keys)
                .Concat(new[] { mob.Combat.Current, mob.Combat.Taunt }).Where(id => id.Length > 0))
                if (!heroes.Contains(hero)) errors.Add($"world.mobs.combat: unknown resident {hero}");
        }
        return errors;
    }

    private static HashSet<string> Unique(IEnumerable<string> values, string path, List<string> errors)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
            if (!result.Add(value)) errors.Add($"{path}: duplicate identity {value}");
        return result;
    }
}
