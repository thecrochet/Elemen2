using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The periodic table of the skins: each skin finds its square by itself (Number, in the Skin Catalog), the small balls
// are photographed once, and the arrows jump from skin to skin over the empty squares.
// It was the menu of the skin shop. It is kept for the page ISOTOPES of the player menu: nothing uses it yet.
// The parts are made by IsotopeTableBuilder.
//
// Secret skins that are not earned yet are NOT shown at all: their square looks like any other dark element.
public class IsotopeTable : MonoBehaviour
{
    [Serializable]
    public class Cell
    {
        public RectTransform Root;
        public Image Fill;
        public Image Outline;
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

    [Header("Colours")]
    public Color AccentColor = new Color(1f, 0.54f, 0.92f);
    public Color EquippedColor = new Color(1f, 0.851f, 0.4f);
    public Color OwnedColor = new Color(0.561f, 0.89f, 1f);
    [Tooltip("The outline of a skin that is still for sale.")]
    public Color ForSaleColor = new Color(0.561f, 0.89f, 1f, 0.45f);
    public Color SelectedFill = new Color(0.29f, 0.09f, 0.26f, 1f);
    public Color OwnedFill = new Color(0.05f, 0.2f, 0.28f, 1f);
    public Color ForSaleFill = new Color(0.015f, 0.07f, 0.105f, 1f);

    [Header("Parts (made by the builder)")]
    public Cell[] Cells;
    [Tooltip("Takes one picture of the small balls.")]
    public Camera ThumbCamera;
    [Tooltip("The small balls, in a square block: one per square of the menu.")]
    public Renderer[] ThumbBalls;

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
    private RenderTexture _thumbTexture;

    private void OnDestroy()
    {
        if (_thumbTexture == null) return;
        if (ThumbCamera != null) ThumbCamera.targetTexture = null;
        _thumbTexture.Release();
        Destroy(_thumbTexture);
    }

    // ------------------------------------------------------------------
    // EACH SKIN GOES TO ITS SQUARE
    // ------------------------------------------------------------------
    public void Arrange()
    {
        _shown.Clear();
        int molecules = 0;

        for (int i = 0; i < Catalog.Count; i++)
        {
            if (Catalog.IsHidden(i)) continue;

            if (_shown.Count >= Cells.Length)
            {
                Debug.LogWarning("IsotopeTable: more skins than Cells (" + Cells.Length + "). The last ones are not shown.", this);
                break;
            }

            PlaceCell(Cells[_shown.Count], Catalog.Skins[i], Catalog.IsMystery(i), ref molecules);
            _shown.Add(i);
        }

        for (int i = 0; i < Cells.Length; i++)
            Cells[i].Root.gameObject.SetActive(i < _shown.Count);
    }

    private void PlaceCell(Cell cell, SkinCatalog.Skin skin, bool mystery, ref int molecules)
    {
        Rect place;
        bool molecule = skin.Kind == SkinCatalog.SkinKind.Molecule;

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

        cell.Root.anchoredPosition = new Vector2(place.x, -place.y);
        cell.Root.sizeDelta = new Vector2(place.width, place.height);

        // the letters: top left of an element, under a molecule, in the middle for the mystery
        cell.Symbol.alignment = mystery ? TextAlignmentOptions.Center : molecule ? TextAlignmentOptions.Bottom : TextAlignmentOptions.TopLeft;
        cell.Symbol.fontSize = mystery ? place.height * 0.7f : molecule ? 17f : 18f;
        cell.Symbol.text = mystery ? MysterySymbol : skin.ShownSymbol;

        RectTransform thumb = cell.Thumb.rectTransform;
        float size = molecule ? place.height * 0.64f : place.height * 0.7f;
        Vector2 corner = molecule ? new Vector2(0.5f, 1f) : new Vector2(1f, 0f);
        thumb.anchorMin = thumb.anchorMax = thumb.pivot = corner;
        thumb.anchoredPosition = molecule ? new Vector2(0f, -2f) : new Vector2(-2f, 2f);
        thumb.sizeDelta = new Vector2(size, size);
        cell.Thumb.enabled = !mystery && skin.Material != null;
    }

    // The closest skin in that direction: the empty squares are jumped over
    public int FindNext(int selected, Vector2Int direction)
    {
        Vector2 from = Cells[selected].Root.anchoredPosition;
        int best = selected;
        float bestScore = float.MaxValue;

        for (int i = 0; i < _shown.Count; i++)
        {
            if (i == selected) continue;

            Vector2 way = Cells[i].Root.anchoredPosition - from;
            float ahead = way.x * direction.x + way.y * direction.y;
            if (ahead < SquareSize * 0.5f) continue;

            float aside = Mathf.Abs(way.x * direction.y) + Mathf.Abs(way.y * direction.x);
            float score = ahead + aside * 2f;
            if (score >= bestScore) continue;

            bestScore = score;
            best = i;
        }

        return best;
    }

    public void DrawCells(int selected)
    {
        int worn = Catalog.EquippedIndex;
        for (int i = 0; i < _shown.Count; i++)
        {
            bool mine = Catalog.IsOwned(_shown[i]);
            Cells[i].Fill.color = i == selected ? SelectedFill : mine ? OwnedFill : ForSaleFill;
            Cells[i].Outline.color = i == selected ? AccentColor : _shown[i] == worn ? EquippedColor : mine ? OwnedColor : ForSaleColor;
        }

        // the outline of the selected square must not be hidden by its neighbours
        Cells[selected].Root.SetAsLastSibling();
    }

    // ------------------------------------------------------------------
    // THE SMALL PICTURES: every skin shows its REAL look, bought or not
    // ------------------------------------------------------------------
    // Call HideThumbs about 3 frames later: one picture is enough
    public void ShowThumbs()
    {
        if (ThumbCamera == null || ThumbBalls == null || ThumbBalls.Length == 0) return;

        // the balls stand in a square block: 36 balls = 6 x 6
        int side = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(ThumbBalls.Length)));

        if (_thumbTexture == null)
        {
            const int size = 96;
            _thumbTexture = new RenderTexture(size * side, size * side, 16, RenderTextureFormat.ARGB32);
            _thumbTexture.antiAliasing = 4;
            ThumbCamera.targetTexture = _thumbTexture;

            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i].Thumb.texture = _thumbTexture;
                Cells[i].Thumb.uvRect = new Rect((float)(i % side) / side, 1f - (float)(i / side + 1) / side, 1f / side, 1f / side);
            }
        }

        for (int i = 0; i < ThumbBalls.Length; i++)
        {
            if (ThumbBalls[i] == null) continue;

            Material material = i < _shown.Count && !Catalog.IsMystery(_shown[i]) ? Catalog.Skins[_shown[i]].Material : null;
            ThumbBalls[i].enabled = material != null;
            if (material != null) ThumbBalls[i].sharedMaterial = material;
        }

        ThumbCamera.enabled = true;
    }

    public void HideThumbs()
    {
        if (ThumbCamera != null) ThumbCamera.enabled = false;
        if (ThumbBalls == null) return;

        foreach (Renderer ball in ThumbBalls)
            if (ball != null) ball.enabled = false;
    }
}
