using UnityEngine;

namespace BrickGame.Data
{
    /// <summary>
    /// Єдина палітра гри. Стиль — «темне ретро»: приглушені, «брудні» кольори (бордо, іржа,
    /// гірчиця, болотна зелень) на майже чорному тлі, текст кольору старого паперу.
    /// Яскравими лишаються тільки те, що гравець мусить помітити: куля, бонуси, вороги.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Background = Hex("09080A");
        public static readonly Color Field = Hex("2A2520");
        public static readonly Color Wall = Hex("857A68");      // стара сталь
        public static readonly Color Panel = Hex("1A1714");
        public static readonly Color PanelLight = Hex("2E2822");
        public static readonly Color Accent = Hex("D9C27A");     // хворобливо-жовтий: заголовки, виділення
        public static readonly Color AccentWarm = Hex("C46A32"); // іржа: рекорди, попередження
        public static readonly Color Primary = Hex("7A2420");    // запечене бордо: головні кнопки
        public static readonly Color Text = Hex("DDD3BA");       // старий папір
        public static readonly Color TextDim = Hex("847A68");
        public static readonly Color Danger = Hex("C0352B");
        public static readonly Color Good = Hex("7E9A45");
        public static readonly Color Unbreakable = Hex("74776F");
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.9f);

        public static readonly Color[] BrickColors =
        {
            Hex("9C2C24"), Hex("B05A2A"), Hex("BFA040"), Hex("62803A"),
            Hex("3F7469"), Hex("3E557F"), Hex("664079"), Hex("94506A")
        };

        public static readonly string[] BrickColorNames =
        {
            "бордовий", "іржавий", "гірчичний", "болотний",
            "мідна зелень", "синій", "фіолетовий", "трояндовий"
        };

        // бонуси — найяскравіші об'єкти на полі, їх має бути видно навіть у темряві
        public static Color BonusColor(BonusType t)
        {
            switch (t)
            {
                case BonusType.ExpandPaddle: return Hex("9BD45A");
                case BonusType.SlowBall: return Hex("5FB4E8");
                case BonusType.ExtraLife: return Hex("F0473C");
                case BonusType.Laser: return Hex("F59A38");
                case BonusType.Catch: return Hex("B57AF0");
                default: return Hex("F2D35A");
            }
        }

        /// <summary>Колір ворогів, що пролітають полем (блідо-зелене «світіння»).</summary>
        public static readonly Color Enemy = Hex("B8E07A");

        public static string BonusName(BonusType t)
        {
            switch (t)
            {
                case BonusType.ExpandPaddle: return "Широка платформа";
                case BonusType.SlowBall: return "Повільна куля";
                case BonusType.ExtraLife: return "Додаткове життя";
                case BonusType.Laser: return "Лазер";
                case BonusType.Catch: return "Липка платформа";
                default: return "Три кулі";
            }
        }

        /// <summary>Коротка підказка, що робить бонус (показується під назвою, коли бонус підібрано).</summary>
        public static string BonusHint(BonusType t)
        {
            switch (t)
            {
                case BonusType.ExpandPaddle: return "платформа ширша на 15 с";
                case BonusType.SlowBall: return "куля повільніша на 15 с";
                case BonusType.ExtraLife: return "+1 життя";
                case BonusType.Laser: return "постріл, 12 с";
                case BonusType.Catch: return "куля прилипає, 15 с";
                default: return "+2 кулі";
            }
        }

        public static Color CellColor(CellData c)
        {
            if (c.type == BrickType.Unbreakable) return Unbreakable;
            return BrickColors[Mathf.Clamp(c.color, 0, BrickColors.Length - 1)];
        }

        /// <summary>Затемнює колір, не змінюючи прозорість.</summary>
        public static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }
    }
}
