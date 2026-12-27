using UnityEngine;

// The 118 known elements: symbol, and place in the table (18 columns, 7 rows).
// The two extra rows of real tables (57-71 and 89-103) are left out: any of those elements that becomes a skin
// uses the single square that stands for its row (column 3).
public static class PeriodicTable
{
    public const int Columns = 18;
    public const int Rows = 7;
    public const int Last = 118;

    private static readonly string[] Symbols =
    {
        "H", "He", "Li", "Be", "B", "C", "N", "O", "F", "Ne", "Na", "Mg", "Al", "Si", "P", "S", "Cl", "Ar",
        "K", "Ca", "Sc", "Ti", "V", "Cr", "Mn", "Fe", "Co", "Ni", "Cu", "Zn", "Ga", "Ge", "As", "Se", "Br", "Kr",
        "Rb", "Sr", "Y", "Zr", "Nb", "Mo", "Tc", "Ru", "Rh", "Pd", "Ag", "Cd", "In", "Sn", "Sb", "Te", "I", "Xe",
        "Cs", "Ba", "La", "Ce", "Pr", "Nd", "Pm", "Sm", "Eu", "Gd", "Tb", "Dy", "Ho", "Er", "Tm", "Yb", "Lu",
        "Hf", "Ta", "W", "Re", "Os", "Ir", "Pt", "Au", "Hg", "Tl", "Pb", "Bi", "Po", "At", "Rn",
        "Fr", "Ra", "Ac", "Th", "Pa", "U", "Np", "Pu", "Am", "Cm", "Bk", "Cf", "Es", "Fm", "Md", "No", "Lr",
        "Rf", "Db", "Sg", "Bh", "Hs", "Mt", "Ds", "Rg", "Cn", "Nh", "Fl", "Mc", "Lv", "Ts", "Og"
    };

    public static string Symbol(int number)
    {
        return number >= 1 && number <= Last ? Symbols[number - 1] : "";
    }

    // x = column (0 to 17), y = row (0 to 6, from the top)
    public static Vector2Int Place(int number)
    {
        if (number <= 1) return new Vector2Int(0, 0);
        if (number == 2) return new Vector2Int(17, 0);
        if (number <= 4) return new Vector2Int(number - 3, 1);
        if (number <= 10) return new Vector2Int(number + 7, 1);
        if (number <= 12) return new Vector2Int(number - 11, 2);
        if (number <= 18) return new Vector2Int(number - 1, 2);
        if (number <= 36) return new Vector2Int(number - 19, 3);
        if (number <= 54) return new Vector2Int(number - 37, 4);
        if (number <= 56) return new Vector2Int(number - 55, 5);
        if (number <= 71) return new Vector2Int(2, 5);
        if (number <= 86) return new Vector2Int(number - 69, 5);
        if (number <= 88) return new Vector2Int(number - 87, 6);
        if (number <= 103) return new Vector2Int(2, 6);
        return new Vector2Int(number - 101, 6);
    }

    // is this element written in the empty table? (one element for each of the two hidden rows)
    public static bool IsDrawn(int number)
    {
        if (number > 57 && number <= 71) return false;
        if (number > 89 && number <= 103) return false;
        return number >= 1 && number <= Last;
    }
}
