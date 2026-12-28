using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The periodic table of the skins, on the page ISOTOPES of the player menu (IsotopesPanel drives it).
// Each skin finds its square by itself (Number, in the Skin Catalog), and the arrows jump from skin to skin over the empty squares.
//   owned    = same size as the others, white border inside the square, bright blue, the ball in colour
//   worn     = the same with a purple border and its light
//   for sale = a small grey ball with its missing pieces, thin dashed border
// The cursor is another object (4 white corners), so it is never confused with the worn skin.
// The parts are made by IsotopeTableBuilder. The pictures of the balls come from IsotopesStage.
//
// Secret skins that are not earned yet are NOT shown at all: their square looks like any other dark element.
public class IsotopeTable : MonoBehaviour
{
    [Serializable]
    public class Cell
    {
        public RectTransform Root;
        public Image Fill;
        public ShopDashes Border;
        public RawImage Thumb;
        public TMP_Text Symbol;
    }

    public SkinCatalog Catalog;
    public string MysterySymbol = "?";

    [Header("Places (pixels, from the top left of the slate)")]
    [Tooltip("Hydrogen's square.")]
    public Vector2 TableStart = new Vector2(402f, 210f);
    [Tooltip("From one square to the next.")]
    public float TableStep = 57.6f;
    public float SquareSize = 54f;
    [Tooltip("The square of the ultimate skin.")]
    public Rect MysteryPlace = new Rect(402f, 632f, 70f, 70f);
    [Tooltip("The first molecule. The next ones go to the right.")]
    public Rect MoleculePlace = new Rect(978f, 632f, 106f, 70f);
    public float MoleculeStep = 115.2f;

    [Header("Owned and worn")]
    [Tooltip("How much bigger than the other squares (pixels). 0 = the same size: more than 3 covers the neighbours.")]
    [Min(0f)] public float OwnedGrow = 0f;
    [Min(0.5f)] public float OwnedLine = 3f;
    public Color OwnedFill = new Color(0.075f, 0.455f, 0.655f, 1f);
    public Color OwnedBorder = Color.white;
    public Color WornBorder = new Color(1f, 0.54f, 0.92f);
    public Color WornGlow = new Color(1f, 0.35f, 0.9f, 0.45f);
    [Min(0f)] public float WornGlowSize = 16f;
    public Color OwnedSymbol = Color.white;
    [Tooltip("Size of the ball (pixels).")]
    [Min(1f)] public float OwnedBall = 34f;

    [Header("For sale")]
    public Color SaleFill = new Color(0.008f, 0.024f, 0.036f, 1f);
    public Color SaleBorder = new Color(0.561f, 0.89f, 1f, 0.38f);
    [Min(0.5f)] public float SaleLine = 1f;
    [Tooltip("Space between two dashes. 0 = a full line.")]
    [Min(0f)] public float SaleGap = 3f;
    public Color SaleSymbol = new Color(0.5f, 0.62f, 0.68f, 1f);
    [Tooltip("Size of the ball (pixels).")]
    [Min(1f)] public float SaleBall = 27f;
    [Tooltip("Molecules: size of the ball (pixels), owned or not.")]
    [Min(1f)] public float MoleculeBall = 35f;

    [Header("Parts (made by the builder)")]
    public Cell[] Cells;
    [Tooltip("The 4 white corners.")]
    public RectTransform Cursor;
    [Tooltip("How far the corners stand from the square (pixels).")]
    public float CursorMargin = 7f;
    public Material ColourLook;
    public Material GreyLook;

    [Header("The card of the selected element (made by the builder)")]
    public RawImage PreviewImage;
    public TMP_Text SymbolText;
    public TMP_Text NumberText;
    public TMP_Text NameText;
    public TMP_Text StatusText;
    public TMP_Text PriceText;

    // the skins on screen: Shown[i] is drawn by Cells[i]
    public IReadOnlyList<int> Shown => _shown;

    private readonly List<int> _shown = new List<int>();
    private readonly List<Rect> _places = new List<Rect>();   // of each shown skin, without the bigger size of the owned ones

    // ------------------------------------------------------------------
    // EACH SKIN GOES TO ITS SQUARE
    // ------------------------------------------------------------------
    public void Arrange()
    {
        _shown.Clear();
        _places.Clear();
        int molecules = 0;

        for (int i = 0; i < Catalog.Count; i++)
        {
            if (Catalog.IsHidden(i)) continue;

            if (_shown.Count >= Cells.Length)
            {
                Debug.LogWarning("IsotopeTable: more skins than Cells (" + Cells.Length + "). The last ones are not shown.", this);
                break;
            }

            PlaceCell(Cells[_shown.Count], i, ref molecules);
            _shown.Add(i);
        }

        for (int i = 0; i < Cells.Length; i++)
        {
            bool used = i < _shown.Count;
            if (Cells[i].Root.gameObject.activeSelf != used) Cells[i].Root.gameObject.SetActive(used);
        }
    }

    private void PlaceCell(Cell cell, int index, ref int molecules)
    {
        SkinCatalog.Skin skin = Catalog.Skins[index];
        bool mystery = Catalog.IsMystery(index), owned = Catalog.IsOwned(index);
        bool molecule = skin.Kind == SkinCatalog.SkinKind.Molecule;

        Rect place;
        if (skin.Source == SkinCatalog.SkinSource.AllSecretLevels) place = MysteryPlace;
        else if (molecule)
        {
            place = MoleculePlace;
            place.x += MoleculeStep * molecules++;
        }
        else
        {
            Vector2Int square = PeriodicTable.Place(skin.Number);
            place = new Rect(TableStart.x + square.x * TableStep, TableStart.y + square.y * TableStep, SquareSize, SquareSize);
        }
        _places.Add(place);

        float grow = owned ? OwnedGrow : 0f;
        cell.Root.anchoredPosition = new Vector2(place.x - grow * 0.5f, -place.y + grow * 0.5f);
        cell.Root.sizeDelta = new Vector2(place.width + grow, place.height + grow);

        // the letters: top left of an element, under a molecule, in the middle for the mystery
        cell.Symbol.alignment = mystery ? TextAlignmentOptions.Center : molecule ? TextAlignmentOptions.Bottom : TextAlignmentOptions.TopLeft;
        cell.Symbol.fontSize = mystery ? place.height * 0.7f : molecule ? 17f : 18f;
        cell.Symbol.text = mystery ? MysterySymbol : skin.ShownSymbol;
        cell.Symbol.color = owned ? OwnedSymbol : SaleSymbol;

        RectTransform thumb = cell.Thumb.rectTransform;
        float ball = molecule ? MoleculeBall : owned ? OwnedBall : SaleBall;
        float size = ball * IsotopesStage.PictureOverBall;
        float space = (size - ball) * 0.5f;                       // the picture is a little bigger than its ball
        float edge = owned ? OwnedLine + 1f : 5f;                 // from the edge of the square: never on the border
        Vector2 corner = molecule ? new Vector2(0.5f, 1f) : new Vector2(1f, 0f);
        thumb.anchorMin = thumb.anchorMax = thumb.pivot = corner;
        thumb.anchoredPosition = molecule ? new Vector2(0f, space - 7f) : new Vector2(space - edge, edge - space);
        thumb.sizeDelta = new Vector2(size, size);
        cell.Thumb.enabled = !mystery && skin.Material != null;
    }

    // the middle of a square
    private Vector2 Middle(int cell) => _places[cell].center;

    // The closest skin in that direction: the empty squares are jumped over. y = 1 is up
    public int FindNext(int selected, Vector2Int direction)
    {
        Vector2 from = Middle(selected);
        int best = selected;
        float bestScore = float.MaxValue;

        for (int i = 0; i < _shown.Count; i++)
        {
            if (i == selected) continue;

            Vector2 way = Middle(i) - from;
            float ahead = way.x * direction.x - way.y * direction.y;   // the places go down, not up
            if (ahead < SquareSize * 0.5f) continue;

            float aside = Mathf.Abs(way.x * direction.y) + Mathf.Abs(way.y * direction.x);
            float score = ahead + aside * 2f;
            if (score >= bestScore) continue;

            bestScore = score;
            best = i;
        }

        return best;
    }

    // colours and borders. Only when the worn skin changes
    public void DrawCells()
    {
        int worn = Catalog.EquippedIndex;
        for (int i = 0; i < _shown.Count; i++)
        {
            Cell cell = Cells[i];
            bool mine = Catalog.IsOwned(_shown[i]), on = _shown[i] == worn;

            cell.Fill.color = mine ? OwnedFill : SaleFill;
            cell.Thumb.material = mine ? ColourLook : GreyLook;
            cell.Border.Set(on ? WornBorder : mine ? OwnedBorder : SaleBorder, mine ? OwnedLine : SaleLine, mine ? 0f : SaleGap,
                on ? WornGlowSize : 0f, WornGlow);

            // its light must not be hidden by its neighbours
            if (on) cell.Root.SetAsLastSibling();
        }
    }

    public void MoveCursor(int selected)
    {
        RectTransform cell = Cells[selected].Root;
        Cursor.anchoredPosition = cell.anchoredPosition + new Vector2(-CursorMargin, CursorMargin);
        Cursor.sizeDelta = cell.sizeDelta + Vector2.one * (CursorMargin * 2f);
    }

    // one picture for all the small balls: each square shows its own part of it
    public void ShowPictures(Texture picture, int side)
    {
        for (int i = 0; i < Cells.Length; i++)
        {
            Cells[i].Thumb.texture = picture;
            Cells[i].Thumb.uvRect = new Rect((float)(i % side) / side, 1f - (float)(i / side + 1) / side, 1f / side, 1f / side);
        }
    }
}
