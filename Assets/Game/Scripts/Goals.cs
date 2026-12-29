using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>What players do for goals.</summary>
    public enum Deed { Chop, Mine, Pick, Make, Build, Raise, Forge, Awaken, Assign, Close, Free, Invite, Lair, Hunt, Super, Temper, Smith, Found }

    public class Goal
    {
        public Deed Deed;
        public int Count = 1, Kind = -1; // kind of the thing, -1 means any
        public string Title, Hint;
        public Bundle Reward;
    }

    /// <summary>The way from the first branch to the strongest portals. Afterwards orders repeat without an end.</summary>
    public static class Goals
    {
        static readonly Goal[] Path =
        {
            new() { Deed = Deed.Pick, Kind = (int)NodeKind.Branch, Count = 3, Title = "Собери 3 кучки веток", Hint = "Наведись на них и нажми F", Reward = new(wood: 2) },
            new() { Deed = Deed.Pick, Kind = (int)NodeKind.Pebble, Count = 3, Title = "Собери 3 кучки камней", Hint = "Лежат на земле, тоже F", Reward = new(stone: 2) },
            new() { Deed = Deed.Pick, Kind = (int)NodeKind.Flax, Count = 2, Title = "Нарви льна", Hint = "Высокие кустики с синими цветами", Reward = new(food: 3) },
            new() { Deed = Deed.Forge, Kind = (int)ItemKind.Hatchet, Title = "Сделай каменный топорик", Hint = "Tab - инвентарь, справа вещи, которые можно сделать", Reward = new(fiber: 4) },
            new() { Deed = Deed.Chop, Count = 2, Title = "Сруби 2 дерева", Hint = "1-4 достают вещи с пояса", Reward = new(food: 4) },
            new() { Deed = Deed.Forge, Kind = (int)ItemKind.Pickaxe, Title = "Сделай кирку", Hint = "Инвентарь, Tab", Reward = new(stone: 4) },
            new() { Deed = Deed.Forge, Kind = (int)ItemKind.Hammer, Title = "Сделай молот", Hint = "Без него ничего не построить", Reward = new(wood: 6) },
            new() { Deed = Deed.Build, Kind = (int)Structure.Campfire, Title = "Разведи костёр", Hint = "B - стройка. Поставь чертёж и бей по нему молотом", Reward = new(food: 5) },
            new() { Deed = Deed.Build, Kind = (int)Structure.Tent, Title = "Поставь палатку", Hint = "В ней ты очнёшься, если погибнешь", Reward = new(hide: 2) },
            new() { Deed = Deed.Build, Kind = (int)Structure.Bench, Title = "Построй верстак", Hint = "Рядом с ним делают лук, щит, кинжал и жезл", Reward = new(fiber: 6) },
            new() { Deed = Deed.Hunt, Count = 3, Title = "Победи 3 диких зверей или мобов", Hint = "Копьё или дубина делаются руками", Reward = new(hide: 3) },
            new() { Deed = Deed.Forge, Kind = (int)ItemKind.Wand, Title = "Сделай жезл", Hint = "Рядом с верстаком, нужны травы", Reward = new(essence: 6) },
            new() { Deed = Deed.Mine, Count = 4, Title = "Разбей 4 валуна или жилы", Hint = "Медь рыжая, уголь чёрный", Reward = new(coal: 4) },
            new() { Deed = Deed.Build, Kind = (int)Structure.Smelter, Title = "Построй плавильню", Hint = "Нужно много камня", Reward = new(copper: 6) },
            new() { Deed = Deed.Make, Kind = (int)Resource.Bronze, Count = 4, Title = "Выплави 4 бронзы", Hint = "Медь и уголь. Уголь можно выжечь из дерева", Reward = new(bronze: 2) },
            new() { Deed = Deed.Build, Kind = (int)Structure.Anvil, Title = "Поставь наковальню", Hint = "У неё куют всё лучшее", Reward = new(bronze: 2) },
            new() { Deed = Deed.Smith, Kind = 2, Title = "Скуй вещь из бронзы", Hint = "Бронзовая кирка откроет железо", Reward = new(hide: 4) },
            new() { Deed = Deed.Make, Kind = (int)Resource.Plank, Count = 10, Title = "Напили 10 досок", Hint = "Коснись верстака", Reward = new(bronze: 2) },
            new() { Deed = Deed.Found, Title = "Разбуди сердце старой крепости", Hint = "Она в центре острова, смотри карту", Reward = new(food: 20, essence: 15) },
            new() { Deed = Deed.Awaken, Title = "Пробуди жителя", Hint = "Коснись его, нужна эссенция", Reward = new(essence: 5) },
            new() { Deed = Deed.Assign, Count = 2, Title = "Дай работу двум жителям", Hint = "M - поселение, страница Жители", Reward = new(food: 10) },
            new() { Deed = Deed.Close, Title = "Закрой портал", Hint = "Он на севере крепости, за частоколом", Reward = new(essence: 10, crystal: 1) },
            new() { Deed = Deed.Make, Kind = (int)Resource.Iron, Count = 6, Title = "Выплави 6 железа", Hint = "Руда в горах и на пустоши, нужна бронзовая кирка", Reward = new(iron: 2) },
            new() { Deed = Deed.Smith, Kind = 3, Title = "Скуй вещь из железа", Hint = "Катана и арбалет открываются с железа", Reward = new(iron: 3, hide: 2) },
            new() { Deed = Deed.Super, Count = 3, Title = "Сделай 3 суперприёма", Hint = "Держи удар, пока оружие не засветится", Reward = new(essence: 10) },
            new() { Deed = Deed.Free, Title = "Освободи пленника", Hint = "Лагеря отмечены на карте красным", Reward = new(food: 15, iron: 3) },
            new() { Deed = Deed.Raise, Count = 2, Title = "Построй или улучши 2 здания", Hint = "Столбы в крепости", Reward = new(plank: 8) },
            new() { Deed = Deed.Build, Kind = (int)Structure.RuneTable, Title = "Поставь стол рун", Hint = "Кристаллы берёт железная кирка", Reward = new(essence: 20) },
            new() { Deed = Deed.Make, Kind = (int)Resource.Steel, Count = 4, Title = "Выплави 4 стали", Hint = "Железо и уголь в плавильне", Reward = new(steel: 2) },
            new() { Deed = Deed.Smith, Kind = 4, Title = "Скуй вещь из стали", Hint = "Это лучшее, что есть на острове", Reward = new(crystal: 2) },
            new() { Deed = Deed.Close, Count = 3, Title = "Закрой 3 портала", Hint = "Они становятся сильнее", Reward = new(essence: 20, crystal: 2) },
            new() { Deed = Deed.Lair, Title = "Забери сокровище тролля", Hint = "Его логово отмечено на карте золотым", Reward = new(crystal: 4, steel: 5) },
        };

        static readonly Goal[] Orders =
        {
            new() { Deed = Deed.Hunt, Count = 12, Title = "Заказ: победи 12 диких мобов", Hint = "", Reward = new(essence: 15, crystal: 1) },
            new() { Deed = Deed.Close, Count = 2, Title = "Заказ: закрой 2 портала", Hint = "", Reward = new(crystal: 2, steel: 3) },
            new() { Deed = Deed.Free, Count = 1, Title = "Заказ: освободи пленника", Hint = "", Reward = new(food: 20, iron: 6) },
            new() { Deed = Deed.Mine, Count = 12, Title = "Заказ: разбей 12 жил", Hint = "", Reward = new(coal: 10, crystal: 1) },
            new() { Deed = Deed.Super, Count = 15, Title = "Заказ: 15 суперприёмов", Hint = "", Reward = new(essence: 20) },
        };

        /// <summary>For tests and hints: the place of a task on the path.</summary>
        public static int IndexOf(Deed deed, int kind = -1) => System.Array.FindIndex(Path, g => g.Deed == deed && (kind < 0 || g.Kind == kind));

        public static int PathLength => Path.Length;
        public static Goal At(int index) => index < Path.Length ? Path[index] : Orders[(index - Path.Length) % Orders.Length];
    }

    public partial class World
    {
        public readonly NetworkVariable<int> Goal = new();
        public readonly NetworkVariable<int> GoalProgress = new();

        /// <summary>Host only. The thing may have been done before its turn came.</summary>
        void CheckGoal()
        {
            Goal goal = Goals.At(Goal.Value);
            bool done = goal.Deed switch
            {
                Deed.Forge when goal.Kind >= 0 => Owns((ItemKind)goal.Kind),
                Deed.Build when goal.Kind >= 0 => CountOf((Structure)goal.Kind) > 0,
                Deed.Found => Founded.Value,
                Deed.Smith => HasTier(goal.Kind),
                _ => false,
            };
            if (done) Progress(goal.Deed, goal.Kind, goal.Count);
        }

        bool HasTier(int wanted)
        {
            foreach (int tier in Tiers) if (tier >= wanted) return true;
            return false;
        }

        /// <summary>Host only: somebody did something useful.</summary>
        public void Progress(Deed deed, int kind = -1, int count = 1)
        {
            Goal goal = Goals.At(Goal.Value);
            if (goal.Deed != deed || (goal.Kind >= 0 && goal.Kind != kind)) return;
            GoalProgress.Value += count;
            if (GoalProgress.Value < goal.Count) return;
            Add(goal.Reward);
            Goal.Value++;
            GoalProgress.Value = 0;
            Say($"Цель выполнена! +{goal.Reward}");
            GoalRpc();
            Save();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void GoalRpc()
        {
            Sfx.Play(Sound.Victory, Sfx.Ear, 0.6f);
            if (Camera.main != null) Fx.Number(Camera.main.transform.position + Camera.main.transform.forward * 1.8f + Vector3.up * 0.3f, "Цель выполнена!", new Color(1f, 0.85f, 0.35f), 0.45f);
        }

        /// <summary>A player finished a super move.</summary>
        [Rpc(SendTo.Server)]
        public void SuperDoneRpc() => Progress(Deed.Super);

        public string GoalText()
        {
            Goal goal = Goals.At(Goal.Value);
            string count = goal.Count > 1 ? $" ({GoalProgress.Value}/{goal.Count})" : "";
            return $"Цель: {goal.Title}{count}";
        }

        public string GoalHint() => Goals.At(Goal.Value).Hint;
    }
}
