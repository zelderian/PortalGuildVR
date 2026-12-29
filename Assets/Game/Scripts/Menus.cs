using System;
using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Content of all menus.</summary>
    public static partial class Menus
    {
        static World World => World.Instance;
        static string line = "", address = "";

        static string Stock()
        {
            const int perLine = 5;
            string text = "Запасы: ";
            int shown = 0;
            for (int i = 0; i < Bundle.Kinds; i++)
            {
                int count = World.Count((Resource)i);
                if (count == 0) continue;
                if (shown > 0) text += shown % perLine == 0 ? ",\n" : ", ";
                text += $"{count} {Bundle.Name((Resource)i)}";
                shown++;
            }
            return shown == 0 ? "Запасов нет" : text;
        }

        static string Short(Bundle cost) => cost.ToString().Replace("эссенции", "эсс.").Replace("кристаллов", "крист.").Replace("дерева", "дер.").Replace("железа", "жел.");

        // ---------- the main menu ----------

        public static void OpenMain()
        {
            if (World != null) Panel.Open(MainPage);
        }

        static Page MainPage()
        {
            if (!World.Founded.Value)
            {
                var alone = new Page { Title = "Ты один на острове", Columns = 1, Body = $"{World.GoalText()}\n{World.GoalHint()}\n{Daylight.Clock}{(Daylight.IsNight ? ", ночь" : "")}\nПоселение появится, когда проснётся сердце крепости" };
                alone.Add("Инвентарь", OpenBag);
                alone.Add("Игра с друзьями", OpenFriends);
                return alone;
            }
            int idle = 0;
            foreach (Villager v in World.Villagers) if (v.State == VillagerState.Home && v.Work == Work.Rest) idle++;
            var page = new Page { Title = "Поселение", Body = $"{World.GoalText()}\n{World.GoalHint()}\n{Daylight.Clock}{(Daylight.IsNight ? ", ночь" : "")}\n{Stock()}" };
            page.Add("Строить", OpenBuild);
            page.Add($"Жители {World.Villagers.Count}/{World.Capacity}{(idle > 0 ? $", без дела {idle}" : "")}", () => OpenVillagers(0));
            page.Add("Портал и отряд", OpenPortal);
            page.Add("Оружие и суперприёмы", () => Panel.Open(MasteryPage));
            page.Add("Инвентарь", OpenBag);
            page.Add("Мои навыки", OpenSkills);
            page.Add("Игра с друзьями", OpenFriends);
            return page;
        }

        public static void OpenSkills() => Panel.Open(SkillsPage);

        static Skill branch = Skill.Combat;
        static string chosenNode;

        /// <summary>Branches on the left, the tree of the chosen branch on the right, the chosen node below it.</summary>
        static Page SkillsPage()
        {
            var page = new Page { Title = "Навыки", Canvas = new Vector2(1.16f, 0.8f) };
            Tabs(page, 1);
            for (int i = 0; i < SkillTree.Branches.Length; i++)
            {
                Skill one = SkillTree.Branches[i];
                int points = SkillTree.Points(one);
                page.Cell(0.03f, 0.15f + i * 0.1f, 0.3f, 0.09f, $"{PlayerSkills.Title(one)}  ур. {PlayerSkills.Level(one)}", () =>
                {
                    branch = one;
                    chosenNode = null;
                }, true, -1, points > 0 ? $"очки: {points}" : "").Selected = one == branch;
            }
            page.Write(0.03f, 0.67f, "Уровни растут от дела: бей, стреляй,\nколдуй, добывай, строй.\nЗа уровень - очко в этой ветке.", 0.85f, TextAnchor.UpperLeft, Dim);

            const float left = 0.38f, top = 0.15f, width = 0.74f, height = 0.4f, size = 0.075f;
            Vector2 Spot(SkillNode node) => new Vector2(left + node.Place.x * (width - size) + size * 0.5f, top + node.Place.y * (height - size) + size * 0.5f);
            foreach (SkillNode node in SkillTree.Nodes)
            {
                if (node.Branch != branch) continue;
                Vector2 at = Spot(node);
                if (node.Needs != null)
                    page.Lines.Add((Spot(SkillTree.Find(node.Needs)), at, SkillTree.Has(node.Id) ? Gold : new Color(0.45f, 0.43f, 0.4f)));
                int icon = node.Spell != Rune.None ? Icons.Of(node.Spell) : node.Look != ItemKind.None ? Icons.Of(node.Look, 2) : Icons.Of(Structure.Tent);
                string id = node.Id;
                PageButton cell = page.Cell(at.x - size * 0.5f, at.y - size * 0.5f, size, size, $"{node.Title}: {node.Use}", () => chosenNode = id, true, icon,
                    SkillTree.Has(node.Id) ? "✓" : node.Cost.ToString());
                cell.Selected = id == chosenNode;
                cell.Tint = SkillTree.Has(node.Id) ? Color.white : SkillTree.Problem(node) == null ? new Color(0.85f, 0.85f, 0.85f) : new Color(0.4f, 0.4f, 0.42f);
            }

            SkillNode chosen = chosenNode != null ? SkillTree.Find(chosenNode) : null;
            if (chosen == null || chosen.Branch != branch)
            {
                page.Write(left, 0.6f, $"{PlayerSkills.Title(branch)}: свободных очков {SkillTree.Points(branch)}\nНаведи на круг, нажми - и узнаешь, что он даёт", 1f, TextAnchor.UpperLeft, Dim);
                return page;
            }
            page.Write(left, 0.59f, chosen.Title, 1.3f, TextAnchor.UpperLeft, Gold);
            string extra = chosen.Spell != Rune.None ? $"\nМана: {Spellbook.Info(chosen.Spell).Mana}. {(Spellbook.Info(chosen.Spell).Held ? "Нарисуй - шар останется на палочке, нажми ещё раз - полетит" : "Действует сразу")}" : "";
            page.Write(left, 0.645f, chosen.Use + extra, 0.9f);
            string problem = SkillTree.Problem(chosen);
            page.Cell(left, 0.715f, 0.4f, 0.065f, problem ?? $"Изучить за {chosen.Cost}", () => SkillTree.Learn(chosen), problem == null);
            return page;
        }

        static Page MasteryPage()
        {
            var page = new Page { Title = "Суперприёмы", Body = "Держи спуск, пока оружие не засветится, и бей.\nЭнергия копится от ударов и парирования" };
            foreach (ItemKind kind in Arsenal.All)
                if (World.Owns(kind)) page.Add($"{Arsenal.Title(kind)} {Mastery.Level(kind)}: {Arsenal.Stats(kind).Super}", () => Panel.Open(() => SuperPage(kind)));
            if (page.Buttons.Count < 14) page.Add("Назад", OpenMain);
            return page;
        }

        static Page SuperPage(ItemKind kind)
        {
            WeaponStats stats = Arsenal.Stats(kind);
            var page = new Page
            {
                Title = stats.Title,
                Body = $"{stats.Super}:\n{stats.SuperUse}\nМастерство {Mastery.Level(kind)}: урон +{Mathf.RoundToInt((Mastery.Bonus(kind) - 1f) * 100f)}%\nЦена приёма: {Mastery.SuperCost(kind)} энергии",
            };
            page.Add("Назад", () => Panel.Open(MasteryPage));
            return page;
        }

        // ---------- structures ----------

        public static void OpenStructure(int id)
        {
            Sfx.Play(Sound.Button, Sfx.Ear);
            Panel.Open(() => PlacedPage(id));
        }

        static Page PlacedPage(int id)
        {
            if (!World.TryGetStructure(id, out Placed placed)) return null;
            StructureInfo info = Constructions.Info(placed.Type);
            var page = new Page { Title = info.Title, Body = info.Use };
            if (!placed.Built) page.Body += $"\nЧертёж: {placed.Hits} из {info.Hits} ударов молотом";
            else
            {
                page.Body += $"\nПрочность {Mathf.CeilToInt(placed.Health)} из {info.Health}";
                for (int i = 0; i < Processes.Count; i++)
                {
                    var process = (Process)i;
                    ProcessInfo work = Processes.Info(process);
                    if (work.Station != placed.Type) continue;
                    if (World.Queue(i) > 0) page.Body += $"\n{work.Title}: ещё {World.Queue(i)}, по {Mathf.RoundToInt(work.Time)} с";
                    bool room = World.Queue(i) < Processes.MaxQueue;
                    page.Add($"{work.Title}: {Short(work.In)} = {work.Out}", () => World.ProcessRpc(process, 1), room && World.CanPay(work.In));
                    page.Add($"{work.Title} x5", () => World.ProcessRpc(process, 5), room && World.CanPay(work.In * 5));
                }
                if (placed.Type is Structure.Bench or Structure.Anvil or Structure.Kettle or Structure.RuneTable) page.Add("Создать вещи", OpenBag);
                if (placed.Type == Structure.RuneTable) Elements(page);
                if (placed.Type == Structure.Kettle) page.Add($"Съесть похлёбку: {World.Stew}", () => World.EatRpc(), World.CanPay(World.Stew));
                if (placed.Type == Structure.Library)
                    foreach (Skill skill in SkillTree.Branches)
                    {
                        string key = "read." + skill;
                        page.Add(Training.Wait(key) > 0f ? $"{PlayerSkills.Title(skill)}: {Training.Later(key)}" : $"Читать: {PlayerSkills.Title(skill)} +{Training.ReadXp(skill)}",
                            () => Training.Study(key, skill, Training.ReadXp(skill), Training.ReadPause), Training.Wait(key) <= 0f);
                    }
                page.Body += $"\n{Stock()}";
            }
            page.Add(placed.Built ? "Разобрать (вернёт половину)" : "Убрать чертёж", () => World.RemoveStructureRpc(id));
            return page;
        }

        // ---------- orders by pointing ----------

        /// <summary>Touching a tree or a rock: who should work here?</summary>
        public static void OpenNode(HarvestNode node)
        {
            Sfx.Play(Sound.Button, Sfx.Ear);
            Vector3 place = node.transform.position;
            Panel.Open(() => OrderPage(node.Info.Work, place, $"{node.Info.Title}: кому поручить?", $"Даёт: {node.Info.Loot}"));
        }

        static Page OrderPage(Work work, Vector3 place, string title, string body)
        {
            var page = new Page { Title = title, Body = $"{body}\nРаботник останется здесь, пока не дашь другое дело" };
            foreach (Villager v in World.Villagers)
            {
                if (page.Buttons.Count >= 14 || v.State is not (VillagerState.Home or VillagerState.Squad)) continue;
                string star = v.Awakened && Rules.Suits(v.Job, work) ? " *" : "";
                int id = v.Id;
                page.Add($"{v.Name}{star}: {Rules.Title(v.Work)}", () =>
                {
                    World.GatherHereRpc(id, work, place);
                    Panel.Close();
                }, v.Work == work || World.HasRoom(work));
            }
            if (page.Buttons.Count == 0) page.Body = "Некому: все заняты или ранены";
            return page;
        }

        // ---------- list of villagers ----------

        static void OpenVillagers(int from) => Panel.Open(() => VillagersPage(from));

        static Page VillagersPage(int from)
        {
            const int perPage = 10;
            var page = new Page { Title = $"Жители: {World.Villagers.Count} из {World.Capacity}", Body = "Новые приходят к южным воротам и сидят в клетках\nу разбойников. Маяк зовёт странников, дома дают место" };
            for (int i = from; i < World.Villagers.Count && i < from + perPage; i++)
            {
                Villager v = World.Villagers[i];
                string doing = v.State switch
                {
                    VillagerState.Guest => "странник у ворот", VillagerState.Wounded => "ранен", VillagerState.Raid => "в рейде", VillagerState.Squad => "в отряде", _ => Rules.Title(v.Work),
                };
                page.Add($"{v.Name}{(v.Awakened ? $" [{v.Rank}]" : "")}: {doing}", () =>
                {
                    line = Chatter.Greeting(v);
                    Panel.Open(() => VillagerPage(v.Id));
                });
            }
            if (World.Villagers.Count > perPage) page.Add("Дальше", () => OpenVillagers(from + perPage < World.Villagers.Count ? from + perPage : 0));
            page.Add("Назад", OpenMain);
            return page;
        }

        // ---------- villagers ----------

        public static void OpenVillager(VillagerNpc npc)
        {
            int id = npc.Id;
            if (!World.TryGet(id, out Villager v)) return;
            line = Chatter.Greeting(v);
            World.TalkRpc(id);
            Sfx.Play(Sound.Button, npc.Chest);
            Panel.Open(() => VillagerPage(id));
        }

        static Page VillagerPage(int id)
        {
            if (!World.TryGet(id, out Villager v)) return null;
            if (v.State == VillagerState.Guest) return GuestPage(v);
            var page = new Page { Title = v.Awakened ? $"{v.Name}: {Rules.Title(v.Job)} ранга {v.Rank}, уровень {v.Level}" : $"{v.Name}, ещё не пробуждён" };
            string facts = $"«{line}»\n{Capital(Rules.Title(v.Trait))}\nНастроение {v.Mood}   Дружба {v.Bond}";
            if (v.Awakened)
            {
                facts += $"\nСила {Mathf.RoundToInt(Rules.Power(v))}   Здоровье {Mathf.RoundToInt(Rules.Toughness(v))}   Опыт {v.Xp}/{Rules.XpToNext(v.Level)}";
                facts += v.Level >= Rules.AbilityLevel ? $"\nУмение: {Rules.Ability(v.Job)}" : $"\nНа {Rules.AbilityLevel} уровне: {Rules.Ability(v.Job)}";
            }
            facts += v.State switch
            {
                VillagerState.Wounded => "\nРанен, лечится",
                VillagerState.Raid => "\nВ рейде",
                VillagerState.Squad => "\nВ отряде",
                _ => $"\nСейчас: {Rules.Title(v.Work)}",
            };
            page.Body = facts;

            if (!v.Awakened) page.Add($"Пробудить: {Rules.AwakenCost} эсс.", () => World.AwakenRpc(id), World.Count(Resource.Essence) >= Rules.AwakenCost);
            else
            {
                page.Add(v.State == VillagerState.Squad ? "Отпустить домой" : "Позвать в отряд", () => World.SquadRpc(id), v.State is VillagerState.Home or VillagerState.Squad);
                Skill taught = Training.Teaches(v.Job);
                string lesson = "lesson." + id;
                int gain = 10 + 4 * v.Level;
                page.Add(Training.Wait(lesson) > 0f ? $"Урок: {Training.Later(lesson)}" : $"Поучиться: {PlayerSkills.Title(taught)} +{gain}",
                    () => Training.Study(lesson, taught, gain, Training.LessonPause), Training.Wait(lesson) <= 0f && v.State is VillagerState.Home or VillagerState.Squad);
                Gear(page, v, false);
                Gear(page, v, true);
            }
            page.Add("Дать работу", () => Panel.Open(() => WorkPage(id)), v.State != VillagerState.Raid);
            page.Add("Работать здесь, рядом со мной", () =>
            {
                World.GatherHereRpc(id, v.Work, Victims.Flat(PlayerBody.Local.HeadPosition));
                Panel.Close();
            }, v.State == VillagerState.Home && v.Work is Work.Woodcutter or Work.Miner or Work.Forager or Work.Guard);
            page.Add("Угостить: 5 еды", () =>
            {
                line = Chatter.Thanks(v);
                World.TreatRpc(id);
            }, World.Count(Resource.Food) >= 5);
            page.Add("Поболтать", () =>
            {
                line = Chatter.Line(v);
                World.TalkRpc(id);
            });
            return page;
        }

        static Page GuestPage(Villager v)
        {
            int id = v.Id;
            var page = new Page { Title = $"{v.Name}, странник" };
            page.Body = $"«{line}»\n{Capital(Rules.Title(v.Trait))}\n" + (v.Awakened ? $"Уже пробуждён: {Rules.Title(v.Job)} ранга {v.Rank}" : "Ещё не пробуждён") + $"\nУйдёт через {Mathf.CeilToInt(v.Timer)} с";
            page.Add($"Позвать: {Rules.InviteCost} еды", () => World.InviteRpc(id), World.Count(Resource.Food) >= Rules.InviteCost);
            page.Add("Отказать", () => World.SendAwayRpc(id));
            return page;
        }

        static void Gear(Page page, Villager v, bool armor)
        {
            int tier = armor ? v.Armor : v.Weapon;
            string name = armor ? "Броня" : "Оружие";
            if (tier >= Crafts.MaxGear) page.Add($"{name} {tier}: лучшее", null, false);
            else page.Add($"{name} {tier + 1}: {Short(Crafts.Gear(tier))}", () => World.GearRpc(v.Id, armor), World.CanPay(Crafts.Gear(tier)) && tier < World.LevelOf(Building.Forge));
        }

        static Page WorkPage(int id)
        {
            if (!World.TryGet(id, out Villager v)) return null;
            var page = new Page { Title = $"Работа для {v.Name}", Body = $"Сейчас: {Rules.Title(v.Work)}\nМеста дают здания. Звёздочка: профессия подходит классу" };
            foreach (Work work in (Work[])Enum.GetValues(typeof(Work)))
            {
                string star = v.Awakened && Rules.Suits(v.Job, work) ? " *" : "";
                page.Add(Capital(Rules.Title(work)) + star, () =>
                {
                    World.WorkRpc(id, work);
                    Panel.Open(() => VillagerPage(id));
                }, v.Work != work && World.HasRoom(work));
            }
            page.Add("Назад", () => Panel.Open(() => VillagerPage(id)));
            return page;
        }

        static string Capital(string text) => char.ToUpper(text[0]) + text.Substring(1);

        // ---------- buildings ----------

        public static void OpenSite(int index)
        {
            Sfx.Play(Sound.Button, Places.Instance.Site(index).Chest);
            Panel.Open(() => SitePage(index));
        }

        static Page SitePage(int index)
        {
            Plot plot = World.PlotAt(index);
            if (plot.Type == Building.None)
            {
                var choice = new Page { Title = "Что построить?", Body = Stock() };
                foreach (Building type in Buildings.Choice)
                    choice.Add(Buildings.Info(type).Title, () => Panel.Open(() => ConfirmPage(index, type)));
                return choice;
            }

            BuildingInfo info = Buildings.Info(plot.Type);
            var page = new Page { Title = plot.Level > 0 ? $"{info.Title}, уровень {plot.Level}" : info.Title };
            page.Body = info.Use;
            if (plot.Level > 0) page.Body += $"\nПрочность {Mathf.CeilToInt(plot.Health)} из {Buildings.Health(plot.Level)}";
            if (info.Work != Work.Rest && plot.Level > 0) page.Body += $"\nРабочих мест: {Buildings.WorkSlots(plot.Level)}";
            page.Body += $"\n{Stock()}";

            if (plot.UnderWork) page.Body += $"\nИдёт стройка: {plot.Hits} из {Buildings.HitsNeeded(plot)} ударов молотом";
            else if (plot.Broken)
            {
                Bundle cost = Buildings.RepairCost(plot.Type, plot.Level);
                page.Add($"Чинить: {Short(cost)}", () => World.StartWorkRpc(index, plot.Type), World.CanPay(cost));
            }
            else if (plot.Level < Buildings.MaxLevel)
            {
                Bundle cost = Buildings.Cost(plot.Type, plot.Level);
                page.Add($"{(plot.Level == 0 ? "Строить" : "Улучшить")}: {Short(cost)}", () => World.StartWorkRpc(index, plot.Type), World.CanPay(cost));
            }
            if (plot.Works)
                switch (plot.Type)
                {
                    case Building.Forge:
                        page.Add("Закалка оружия", () => Panel.Open(ForgePage));
                        break;
                    case Building.Infirmary:
                        page.Add($"Сварить зелья: {Short(Crafts.Potion)}", () => World.BrewRpc(), World.CanPay(Crafts.Potion));
                        break;
                    case Building.MageTower:
                        page.Add("Слова силы", OpenWords);
                        break;
                }
            if (index > Buildings.WallsPlot) page.Add("Разобрать", () => World.DemolishRpc(index));
            page.Columns = page.Buttons.Count > 1 ? 2 : 1;
            return page;
        }

        static Page ConfirmPage(int index, Building type)
        {
            if (World.PlotAt(index).Type != Building.None) return SitePage(index);
            BuildingInfo info = Buildings.Info(type);
            Bundle cost = Buildings.Cost(type, 0);
            var page = new Page { Title = info.Title, Body = $"{info.Use}\nЦена: {cost}\n{Stock()}" };
            page.Add("Строить", () => World.StartWorkRpc(index, type), World.CanPay(cost));
            page.Add("Назад", () => Panel.Open(() => SitePage(index)));
            return page;
        }

        // ---------- forge ----------

        static Page ForgePage()
        {
            string problem = World.TemperProblem();
            Bundle cost = Crafts.Temper(World.WeaponLevel.Value);
            var page = new Page { Title = "Кузница", Body = $"Закалка оружия +{World.WeaponLevel.Value}: каждая даёт +20% урона всему оружию\n{Stock()}" };
            if (World.Tempering.Value) page.Body += "\nИдёт закалка, бей молотом по наковальне";
            page.Add($"Закалить: {problem ?? Short(cost)}", () =>
            {
                World.TemperRpc();
                Panel.Close();
            }, problem == null && World.CanPay(cost));
            page.Add("Назад", () => OpenSite(Buildings.ForgePlot));
            return page;
        }

        // ---------- portal ----------

        public static void OpenPortal() => Panel.Open(() =>
        {
            float power = World.SquadPower();
            var page = new Page { Title = "Портал и отряд" };
            page.Body = World.Portal.Value switch
            {
                PortalState.Closed => $"Портал откроется через {World.Seconds.Value} с",
                PortalState.Breach => "ПРОРЫВ! Защищай сердце поселения",
                _ => $"{Bestiary.Title(World.PortalTheme.Value)}, ранг {World.PortalRank.Value}. До прорыва {World.Seconds.Value} с",
            };
            page.Body += $"\nВ отряде {Squad.Size} из {Rules.SquadLimit}, сила {Mathf.RoundToInt(power)}";
            if (World.Portal.Value == PortalState.Open)
                page.Body += $"\nШанс отряда без тебя: {Mathf.RoundToInt(Rules.SquadChance(power, World.PortalRank.Value) * 100f)}%";
            int feast = 4 * World.Villagers.Count;
            page.Add("Отправить отряд", () => World.SendSquadRpc(), power > 0f && World.CanEnterPortal);
            page.Add("Открыть портал сейчас", () => World.CallPortalRpc(), World.Portal.Value == PortalState.Closed);
            page.Add($"Устроить пир: {feast} еды", () => World.FeastRpc(), World.Count(Resource.Food) >= feast);
            return page;
        });

        // ---------- friends ----------

        public static void OpenFriends() => Panel.Open(() =>
        {
            var page = new Page { Title = "Игра с друзьями", Columns = 1 };
            page.Body = $"Игроков: {NetworkPlayer.All.Count} из 3\n{Session.Instance.Status}\n" + (Session.Instance.IsOpen
                ? $"Друг рядом найдёт сам. Из другого дома нужна общая\nсеть (Radmin VPN, Hamachi) и адрес: {Session.Instance.Address}"
                : "Открой свою игру или войди к другу");
            page.Add("Открыть игру друзьям", Session.Instance.OpenGame);
            page.Add("Найти игру рядом", Session.Instance.FindGame);
            page.Add("Войти по адресу", () => Panel.Open(AddressPage));
            return page;
        });

        static Page AddressPage()
        {
            var page = new Page { Title = "Адрес друга", Body = address == "" ? "_" : address, Columns = 3 };
            foreach (string key in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", ":" })
                page.Add(key, () => address = address.Length < 21 ? address + key : address);
            page.Add("Стереть", () => address = address.Length > 0 ? address.Substring(0, address.Length - 1) : "");
            page.Add("Назад", OpenFriends);
            page.Add("Войти", () =>
            {
                Session.Instance.Join(address);
                OpenFriends();
            }, Session.TryParse(address, out _, out _));
            return page;
        }

        // ---------- words of power ----------

        public static void OpenWords() => Panel.Open(() =>
        {
            VoiceWords.Tick();
            var page = new Page
            {
                Title = "Слова силы",
                Body = "Придумай слово для руны и запиши его 2-3 раза. Говори его,\nпока держишь курок жезла: руна со словом в полтора раза сильнее,\nодно слово без руны тоже работает" +
                    (VoiceWords.Note == "" ? "" : $"\n{VoiceWords.Note}"),
            };
            foreach (Rune rune in RuneRecognizer.Runes)
            {
                int count = VoiceWords.Count(rune);
                page.Add($"{Spellbook.Info(rune).Title}{(count > 0 ? $": записано {count}" : "")}", () => VoiceWords.Record(rune), !VoiceWords.Recording && Spellbook.Known(rune));
            }
            page.Add("Забыть все слова", () =>
            {
                foreach (Rune rune in RuneRecognizer.Runes) VoiceWords.Forget(rune);
            }, VoiceWords.Any);
            return page;
        });
    }
}
