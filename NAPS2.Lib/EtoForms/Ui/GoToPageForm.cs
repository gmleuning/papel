using Eto.Forms;
using NAPS2.EtoForms.Layout;

namespace NAPS2.EtoForms.Ui;

/// <summary>
/// Asks for a page number to jump to in the viewer.
/// </summary>
public class GoToPageForm : EtoDialogBase
{
    private readonly NumericStepper _page = new() { DecimalPlaces = 0, Increment = 1 };
    private readonly int _pageCount;

    public GoToPageForm(Naps2Config config, int currentPage, int pageCount) : base(config)
    {
        _pageCount = pageCount;
        _page.MinValue = 1;
        _page.MaxValue = Math.Max(pageCount, 1);
        _page.Value = currentPage;
    }

    /// <summary>The 1-based page the user picked, or null if cancelled.</summary>
    public int? Result { get; private set; }

    protected override void BuildLayout()
    {
        Title = "Go to page";
        FormStateController.RestoreFormState = false;
        FormStateController.FixedHeightLayout = true;

        LayoutController.Content = L.Column(
            L.Row(
                C.Label("Page").AlignCenter(),
                _page.Width(80),
                C.Label($"of {_pageCount}").AlignCenter()
            ),
            L.Row(
                C.Filler(),
                L.OkCancel(
                    C.OkButton(this, () => Result = (int) Math.Round(_page.Value)),
                    C.CancelButton(this))
            )
        );
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _page.Focus();
    }
}
