using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.GameLogic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NitroxClient.MonoBehaviours.Gui.InGame;

/// <summary>
/// The scroll of a large grid in the PDA's inventory page (docs/coop/LARGE_STORAGE.md, <see cref="LargeStorage" />). The game draws a grid as tall as the container; a grid higher than
/// <see cref="StorageSizeRules.VISIBLE_ROWS" /> rows is put into a window of that many rows (a <see cref="RectMask2D" /> that hides and blocks the rest) and moved up and down inside it, a whole row
/// at a time, by the mouse wheel over the grid or by a scrollbar to its right. The scrollbar is a copy of one of the PDA's own scrollbars, so it looks like the rest of the PDA.
/// </summary>
/// <remarks>
/// The hierarchy is <c>parent / NitroxLargeStorage (this, where the grid was) / Viewport (mask) / grid</c>, with the scrollbar next to the viewport. The game keeps addressing the grid
/// (<c>uGUI_ItemsContainer</c>) as before; only its parent changes. The window takes over the grid's own anchors, pivot and position, so an eight-row grid ends up exactly where the game puts one.
/// A grid that is eight rows or lower (the storage grid is shared by every container, a bioreactor too) is shown whole, without a scrollbar.
/// </remarks>
public sealed class LargeStorageScroll : MonoBehaviour, IScrollHandler
{
    private const float SCROLLBAR_GAP = 10f;
    private const float FALLBACK_SCROLLBAR_WIDTH = 12f;
    private const float FALLBACK_CELL_SIZE = 71f;

    private RectTransform wrapper;
    private RectTransform grid;
    private Scrollbar scrollbar;

    private int rows;
    private int topRow;
    private float cellHeight = FALLBACK_CELL_SIZE;
    private bool settingScrollbar;

    /// <summary>Called after the game has sized the grid of <paramref name="ui" /> for a container of <paramref name="width" /> by <paramref name="height" /> cells.</summary>
    public static void OnGridResized(uGUI_ItemsContainer ui, int width, int height)
    {
        if (!ui || ui.GetComponentsInParent<uGUI_InventoryTab>(true).Length == 0 || ui.transform is not RectTransform gridTransform)
        {
            return;
        }

        LargeStorageScroll scroll = gridTransform.parent && gridTransform.parent.parent ? gridTransform.parent.parent.GetComponent<LargeStorageScroll>() : null;
        if (!scroll)
        {
            if (height <= StorageSizeRules.VISIBLE_ROWS)
            {
                return;
            }
            scroll = Wrap(gridTransform);
        }
        scroll.Layout(width, height);
    }

    private static LargeStorageScroll Wrap(RectTransform grid)
    {
        int layer = grid.gameObject.layer;

        GameObject wrapperObject = new("NitroxLargeStorage", typeof(RectTransform)) { layer = layer };
        RectTransform wrapper = (RectTransform)wrapperObject.transform;
        wrapper.SetParent(grid.parent, false);
        wrapper.SetSiblingIndex(grid.GetSiblingIndex());
        wrapper.anchorMin = grid.anchorMin;
        wrapper.anchorMax = grid.anchorMax;
        wrapper.pivot = grid.pivot;
        wrapper.anchoredPosition = grid.anchoredPosition;
        wrapper.localScale = grid.localScale;
        wrapper.localRotation = grid.localRotation;
        wrapper.sizeDelta = grid.sizeDelta;

        GameObject viewportObject = new("Viewport", typeof(RectTransform), typeof(RectMask2D)) { layer = layer };
        RectTransform viewport = (RectTransform)viewportObject.transform;
        viewport.SetParent(wrapper, false);
        Stretch(viewport);

        // Something to hit under the grid, so that the mouse wheel over an empty part of it still reaches this component
        GameObject hitAreaObject = new("ScrollHitArea", typeof(RectTransform), typeof(Image)) { layer = layer };
        RectTransform hitArea = (RectTransform)hitAreaObject.transform;
        hitArea.SetParent(viewport, false);
        Stretch(hitArea);
        Image hitImage = hitAreaObject.GetComponent<Image>();
        hitImage.color = new Color(0f, 0f, 0f, 0f);
        hitImage.raycastTarget = true;

        Vector2 size = grid.rect.size;
        grid.SetParent(viewport, false);
        grid.anchorMin = new Vector2(0.5f, 1f);
        grid.anchorMax = new Vector2(0.5f, 1f);
        grid.pivot = new Vector2(0.5f, 1f);
        grid.sizeDelta = size;
        grid.anchoredPosition = Vector2.zero;
        grid.localScale = Vector3.one;
        grid.localRotation = Quaternion.identity;

        LargeStorageScroll scroll = wrapperObject.AddComponent<LargeStorageScroll>();
        scroll.wrapper = wrapper;
        scroll.grid = grid;
        scroll.scrollbar = CreateScrollbar(grid, wrapper, layer);
        scroll.scrollbar.onValueChanged.AddListener(scroll.OnScrollbarChanged);
        Log.Info($"[LargeStorage] Scrolling grid made for {grid.name} (scrollbar {(scroll.scrollbar.name.StartsWith("Nitrox") ? "drawn by Nitrox" : "copied from the PDA")})");
        return scroll;
    }

    private void Layout(int width, int height)
    {
        rows = Mathf.Max(0, height);
        Vector2 size = grid.rect.size;
        float measured = height > 0 ? size.y / height : 0f;
        // The game sizes the grid to whole cells; if it did not (the game changed), fall back to the size of the game's cells
        cellHeight = measured > 1f ? measured : FALLBACK_CELL_SIZE;
        float gridWidth = size.x > 1f ? size.x : width * FALLBACK_CELL_SIZE;

        grid.anchorMin = new Vector2(0.5f, 1f);
        grid.anchorMax = new Vector2(0.5f, 1f);
        grid.pivot = new Vector2(0.5f, 1f);

        int visibleRows = StorageSizeRules.VisibleRows(rows);
        wrapper.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, gridWidth);
        wrapper.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, visibleRows * cellHeight);

        bool scrolls = StorageSizeRules.MaxTopRow(rows) > 0;
        scrollbar.gameObject.SetActive(scrolls);
        scrollbar.size = StorageSizeRules.ScrollbarSize(rows);
        scrollbar.numberOfSteps = scrolls ? StorageSizeRules.MaxTopRow(rows) + 1 : 0;

        topRow = StorageSizeRules.ClampTopRow(topRow, rows);
        Apply();
    }

    private void OnEnable()
    {
        // Every time the PDA opens, a container starts at its top row
        topRow = 0;
        if (grid)
        {
            Apply();
        }
    }

    private void LateUpdate()
    {
        // The game may place the grid again (it still thinks it is where it was): keep it where the scroll wants it
        if (grid)
        {
            Vector2 wanted = new(0f, topRow * cellHeight);
            if (grid.anchoredPosition != wanted)
            {
                grid.anchoredPosition = wanted;
            }
        }
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (eventData == null || StorageSizeRules.MaxTopRow(rows) == 0)
        {
            return;
        }
        int next = StorageSizeRules.ScrollByWheel(topRow, eventData.scrollDelta.y, rows);
        if (next != topRow)
        {
            topRow = next;
            Apply();
        }
    }

    private void OnScrollbarChanged(float value)
    {
        if (settingScrollbar)
        {
            return;
        }
        int next = StorageSizeRules.TopRowFromScrollbar(value, rows);
        if (next != topRow)
        {
            topRow = next;
            Apply();
        }
    }

    private void Apply()
    {
        grid.anchoredPosition = new Vector2(0f, topRow * cellHeight);
        if (scrollbar)
        {
            settingScrollbar = true;
            try
            {
                scrollbar.value = StorageSizeRules.ScrollbarValue(topRow, rows);
            }
            finally
            {
                settingScrollbar = false;
            }
        }
    }

    private static Scrollbar CreateScrollbar(RectTransform grid, RectTransform wrapper, int layer)
    {
        Scrollbar scrollbar = CopyPdaScrollbar(grid, wrapper);
        if (!scrollbar)
        {
            scrollbar = BuildScrollbar(wrapper, layer);
        }

        RectTransform rect = (RectTransform)scrollbar.transform;
        float barWidth = rect.rect.width;
        if (barWidth < 2f || barWidth > 60f)
        {
            barWidth = FALLBACK_SCROLLBAR_WIDTH;
        }
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(SCROLLBAR_GAP, 0f);
        rect.sizeDelta = new Vector2(barWidth, 0f);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;

        scrollbar.direction = Scrollbar.Direction.TopToBottom;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        scrollbar.value = 0f;
        return scrollbar;
    }

    /// <summary>A copy of a vertical scrollbar of the PDA (the databank's, the log's...), without whatever it was wired to.</summary>
    private static Scrollbar CopyPdaScrollbar(RectTransform grid, RectTransform wrapper)
    {
        uGUI_PDA[] pdas = grid.GetComponentsInParent<uGUI_PDA>(true);
        uGUI_PDA pda = pdas.Length > 0 ? pdas[0] : null;
        if (!pda)
        {
            return null;
        }

        Scrollbar source = null;
        foreach (Scrollbar candidate in pda.GetComponentsInChildren<Scrollbar>(true))
        {
            if (candidate.GetComponentsInParent<LargeStorageScroll>(true).Length > 0)
            {
                continue;
            }
            if (candidate.direction is Scrollbar.Direction.BottomToTop or Scrollbar.Direction.TopToBottom && candidate.handleRect)
            {
                source = candidate;
                break;
            }
        }
        if (!source)
        {
            return null;
        }

        GameObject copy = Instantiate(source.gameObject, wrapper, false);
        copy.name = "Scrollbar";
        copy.SetActive(true);
        Scrollbar scrollbar = copy.GetComponent<Scrollbar>();
        // The copy's listeners still point at the original's scroll view: drop them all
        scrollbar.onValueChanged = new Scrollbar.ScrollEvent();
        scrollbar.interactable = true;
        return scrollbar;
    }

    /// <summary>A plain blue scrollbar for when the PDA has none to copy.</summary>
    private static Scrollbar BuildScrollbar(RectTransform wrapper, int layer)
    {
        GameObject barObject = new("NitroxScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar)) { layer = layer };
        RectTransform bar = (RectTransform)barObject.transform;
        bar.SetParent(wrapper, false);
        bar.sizeDelta = new Vector2(FALLBACK_SCROLLBAR_WIDTH, 0f);
        barObject.GetComponent<Image>().color = new Color(0.55f, 0.8f, 1f, 0.15f);

        GameObject areaObject = new("Sliding Area", typeof(RectTransform)) { layer = layer };
        RectTransform area = (RectTransform)areaObject.transform;
        area.SetParent(bar, false);
        Stretch(area);

        GameObject handleObject = new("Handle", typeof(RectTransform), typeof(Image)) { layer = layer };
        RectTransform handle = (RectTransform)handleObject.transform;
        handle.SetParent(area, false);
        Stretch(handle);
        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.color = new Color(0.27f, 0.62f, 1f, 0.9f);

        Scrollbar scrollbar = barObject.GetComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        return scrollbar;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
