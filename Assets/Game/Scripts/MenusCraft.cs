using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Inventory with crafting, building, the sleeping heart, the table of runes.</summary>
    public static partial class Menus
    {
        const float Cell = 0.07f, Step = 0.076f;
        static readonly Color Lack = new Color(1f, 0.45f, 0.35f), Dim = new Color(0.68f, 0.66f, 0.6f), Gold = new Color(1f, 0.82f, 0.4f);

        static ItemKind wanted = ItemKind.Hatchet;
        static ItemKind picked; // a thing from the bag that waits for a place on the belt
        static Structure planned = Structure.Campfire;

        static Vector3 Here => NetworkPlayer.Local != null ? NetworkPlayer.Local.Chest : PlayerBody.Local.HeadPosition;

        /// <summary>Switches between the big screens.</summary>
        static void Tabs(Page page, int now)
        {
            (string, System.Action)[] tabs = { ("Вещи", OpenBag), ("Навыки", OpenSkills), ("Стройка", OpenBuild), ("Поселение", OpenMain) };
            for (int i = 0; i < tabs.Length; i++)
                page.Cell(0.03f + i * 0.205f, 0.075f, 0.195f, 0.048f, tabs[i].Item1, tabs[i].Item2).Selected = i == now;
        }

        // ---------- things ----------

        public static void OpenBag()
        {
            if (World != null) Panel.Open(BagPage);
        }

        static Page BagPage()
        {
            var page = new Page { Title = "Инвентарь", Canvas = new Vector2(1.16f, 0.8f) };
            Tabs(page, 0);
            const float left = 0.03f, right = 0.6f;

            int at = 0;
            for (int i = 0; i < Bundle.Kinds; i++)
            {
                var kind = (Resource)i;
                int count = World.Count(kind);
                if (count == 0) continue;
                PageButton cell = page.Cell(left + at % 7 * Step, 0.145f + at / 7 * Step, Cell, Cell, Bundle.Title(kind), kind == Resource.Food ? () => World.SnackRpc() : null, true, Icons.Of(kind), count.ToString());
                if (kind == Resource.Food) cell.Hint = "Еда: нажми, чтобы перекусить (2 еды, +25 здоровья)";
                at++;
            }
            if (at == 0) page.Write(left + 0.26f, 0.23f, "Пусто. Собирай ветки, камни и лён:\nнаведись и нажми F", 1f, TextAnchor.UpperCenter, Dim);

            page.Write(left, 0.39f, "Пояс, клавиши 1-4", 0.9f, color: Dim);
            for (int i = 0; i < Belt.Slots; i++)
            {
                int slot = i;
                Equipment there = OnBelt(slot);
                PageButton cell = Thing(page, left + i * Step, 0.42f, there, () => PressSlot(slot, there));
                cell.Selected = picked != ItemKind.None;
                cell.Hint = picked != ItemKind.None ? $"Положить сюда: {Arsenal.Title(picked)}" : there == null ? $"Место {i + 1}" : there.IsHeld ? $"{Name(there)}: в руке" : $"{Name(there)}: убрать в сумку";
            }
            if (World.Potions.Value > 0) page.Cell(left + 5f * Step, 0.42f, Cell, Cell, "Зелье: выпить", PotionFlask.Drink, true, Icons.Of(ItemKind.Potion, 1), World.Potions.Value.ToString());

            page.Write(left, 0.515f, "Сумка", 0.9f, color: Dim);
            at = 0;
            foreach (Equipment item in Equipment.All)
            {
                if (!item.InBag || at >= 21) continue;
                Equipment thing = item;
                PageButton cell = Thing(page, left + at % 7 * Step, 0.545f + at / 7 * Step, item, () => PressBag(thing));
                cell.Selected = picked == item.Kind;
                cell.Hint = $"{Name(item)}: повесить на пояс";
                at++;
            }

            // What can be made.
            page.Write(right, 0.14f, "Создать", 0.9f, color: Dim);
            at = 0;
            foreach (ItemKind kind in Crafts.All)
            {
                int tier = World.Tier(kind), next = Crafts.Next(kind, tier), show = next == 0 ? Crafts.Tiers : next;
                bool ready = next > 0 && World.CraftProblem(kind, Here) == null && World.CanPay(Crafts.Cost(kind, next));
                ItemKind choice = kind;
                PageButton cell = page.Cell(right + at % 7 * Step, 0.17f + at / 7 * Step, Cell, Cell, Crafts.Title(kind, show), () => wanted = choice, true, Icons.Of(kind, show), next == 0 ? "есть" : "");
                cell.Selected = kind == wanted;
                cell.Tint = ready ? new Color(0.85f, 1.25f, 0.85f) : new Color(0.75f, 0.75f, 0.75f);
                at++;
            }
            Recipe(page, right, 0.415f);
            return page;
        }

        static void Recipe(Page page, float x, float y)
        {
            int tier = World.Tier(wanted), next = Crafts.Next(wanted, tier), show = next == 0 ? Crafts.Tiers : next;
            page.Cell(x, y, 0.13f, 0.13f, "", null, true, Icons.Of(wanted, show));
            page.Write(x + 0.145f, y, Crafts.Title(wanted, show), 1.15f, color: Gold);
            page.Write(x + 0.145f, y + 0.035f, Crafts.Info(wanted).Use, 0.9f);
            if (Arsenal.Has(wanted)) page.Write(x + 0.145f, y + 0.095f, $"Урон {Mathf.RoundToInt(Arsenal.Stats(wanted).Damage * Crafts.Power(show))}{(tier > 0 && next > 0 ? $", сейчас {Mathf.RoundToInt(Arsenal.Stats(wanted).Damage * Crafts.Power(tier))}" : "")}", 0.9f, color: Dim);
            if (next == 0) return;
            Price(page, x, y + 0.145f, Crafts.Cost(wanted, next));
            string problem = World.CraftProblem(wanted, Here);
            ItemKind kind = wanted;
            page.Cell(x, y + 0.255f, 0.526f, 0.065f, problem ?? (tier > 0 && wanted != ItemKind.Potion ? "Улучшить" : "Создать"), () => World.CraftRpc(kind), problem == null && World.CanPay(Crafts.Cost(wanted, next)));
        }

        /// <summary>Row of needed resources with what there is now.</summary>
        static void Price(Page page, float x, float y, Bundle cost)
        {
            int at = 0;
            for (int i = 0; i < Bundle.Kinds; i++)
            {
                if (cost[i] == 0) continue;
                var kind = (Resource)i;
                bool enough = World.Count(kind) >= cost[i];
                page.Cell(x + at * 0.088f, y, 0.08f, 0.08f, $"{Bundle.Title(kind)}: {Bundle.From(kind)}", null, true, Icons.Of(kind), enough ? $"{World.Count(kind)}/{cost[i]}" : $"<color=#ff7a60>{World.Count(kind)}/{cost[i]}</color>");
                at++;
            }
        }

        static string Name(Equipment item) => Crafts.Title(item.Kind, World.Tier(item.Kind));

        static Equipment OnBelt(int slot) => Equipment.All.Find(e => e.Owned && !e.InBag && e.Kind != ItemKind.Potion && e.Place == slot);

        static PageButton Thing(Page page, float x, float y, Equipment item, System.Action press) =>
            page.Cell(x, y, Cell, Cell, item != null ? Name(item) : "", press, true, item != null ? Icons.Of(item.Kind, World.Tier(item.Kind)) : -1, item != null && item.IsHeld ? "в руке" : "");

        static void PressBag(Equipment item)
        {
            int free = -1;
            for (int i = Belt.Slots - 1; i >= 0; i--) if (OnBelt(i) == null) free = i;
            if (free >= 0)
            {
                item.PutOnBelt(free);
                picked = ItemKind.None;
            }
            else picked = picked == item.Kind ? ItemKind.None : item.Kind;
        }

        static void PressSlot(int slot, Equipment there)
        {
            if (picked != ItemKind.None)
            {
                if (there == null || !there.IsHeld) Equipment.Find(picked).PutOnBelt(slot);
                picked = ItemKind.None;
            }
            else if (there != null) there.PutInBag();
        }

        // ---------- building ----------

        public static void OpenBuild()
        {
            if (World != null) Panel.Open(BuildPage);
        }

        static Page BuildPage()
        {
            var page = new Page { Title = "Стройка", Canvas = new Vector2(1.16f, 0.62f) };
            Tabs(page, 2);
            for (int i = 0; i < Constructions.Count; i++)
            {
                var type = (Structure)i;
                StructureInfo info = Constructions.Info(type);
                PageButton cell = page.Cell(0.03f + i % 5 * 0.108f, 0.15f + i / 5 * 0.108f, 0.1f, 0.1f, info.Title, () =>
                {
                    if (planned == type && World.CanPay(info.Cost)) Placement.Instance.Begin(type);
                    planned = type;
                }, true, Icons.Of(type));
                cell.Selected = planned == type;
                cell.Tint = World.CanPay(info.Cost) ? new Color(0.85f, 1.25f, 0.85f) : new Color(0.75f, 0.75f, 0.75f);
            }
            const float x = 0.6f, y = 0.15f;
            StructureInfo chosen = Constructions.Info(planned);
            page.Cell(x, y, 0.15f, 0.15f, "", null, true, Icons.Of(planned));
            page.Write(x + 0.165f, y, chosen.Title, 1.15f, color: Gold);
            page.Write(x + 0.165f, y + 0.035f, chosen.Use, 0.9f);
            Price(page, x, y + 0.17f, chosen.Cost);
            bool hammer = World.Owns(ItemKind.Hammer);
            page.Write(x, y + 0.27f, hammer ? "Поставь чертёж и бей по нему молотом" : "Без молота чертёж не достроить. Сначала сделай молот", 0.85f, color: hammer ? Dim : Lack);
            Structure what = planned;
            page.Cell(x, y + 0.31f, 0.526f, 0.065f, "Поставить", () => Placement.Instance.Begin(what), World.CanPay(chosen.Cost));
            return page;
        }

        // ---------- the old fort ----------

        public static void OpenHeart() => Panel.Open(() =>
        {
            if (World.Founded.Value) return MainPage();
            var page = new Page
            {
                Title = "Спящее сердце крепости", Columns = 1,
                Body = $"Кто-то погасил его много лет назад.\nРазбуди, и к огню придут люди: они работают,\nстроят и ходят с тобой в рейды. Но с ними\nпроснётся и портал, откуда приходят мобы\n\nЦена: {Crafts.Heart}\n{Stock()}",
            };
            page.Add("Разбудить", () => World.FoundRpc(), World.CanPay(Crafts.Heart));
            return page;
        });

        // ---------- table of runes ----------

        static void Elements(Page page)
        {
            for (int i = 1; i <= 4; i++)
            {
                var element = (Element)i;
                Bundle cost = Crafts.Cost(element);
                if (World.Owns(element)) page.Body += $"\nЧары: {Arsenal.Title(element)}. {Crafts.Use(element)}";
                else page.Add($"{Arsenal.Title(element)}: {Short(cost)}", () => World.LearnRpc(element), World.CanPay(cost));
            }
            page.Add("Чары на оружие", () => Panel.Open(EnchantPage), World.Elements.Value != 0);
        }

        static Page EnchantPage()
        {
            var page = new Page { Title = "Чары на оружие", Body = "Нажимай на оружие, чтобы сменить чары" };
            foreach (Equipment item in Equipment.All)
            {
                var weapon = item.GetComponent<Weapon>();
                if (weapon == null || !item.Owned || page.Buttons.Count >= 18) continue;
                page.Add($"{weapon.Stats.Title}: {Arsenal.Title(weapon.Element)}", () =>
                {
                    var next = weapon.Element;
                    do next = (Element)(((int)next + 1) % 5);
                    while (!World.Owns(next));
                    Weapon.Enchant(weapon.Kind, next);
                }, World.Elements.Value != 0);
            }
            return page;
        }
    }
}
