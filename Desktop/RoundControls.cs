using System.Windows.Controls.Primitives;

namespace UltraFocus;

public partial class Shell
{
    int rounds = 1, breakMinutes = 5;

    FrameworkElement RoundFields(int count, int pause, Action<int,int> changed)
    {
        var n = Input(count.ToString(), "Number of focus rounds");
        var rest = Input(pause.ToString(), "Break length in minutes");
        n.MaxLength = 2;
        rest.MaxLength = 3;
        rest.IsEnabled = count > 1;

        StackPanel Stepper(string title, TextBox box, int limit)
        {
            box.TextAlignment = TextAlignment.Center;
            box.GotKeyboardFocus += (_,_) => box.SelectAll();
            Button Step(int step)
            {
                var b = Button(step > 0 ? "+" : "−", () =>
                {
                    int.TryParse(box.Text, out var value);
                    box.Text = Math.Clamp(value + step,1,limit).ToString();
                });
                b.Padding = new Thickness(0);
                b.Width = 31;
                b.FontSize = 17;
                b.SetBinding(IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=box});
                System.Windows.Automation.AutomationProperties.SetName(b,(step > 0 ? "Increase " : "Decrease ") + title);
                return b;
            }
            var line = new DockPanel();
            var less = Space(Step(-1),right:4);
            var more = Space(Step(1),left:4);
            DockPanel.SetDock(more,Dock.Right);
            line.Children.Add(less);
            line.Children.Add(more);
            line.Children.Add(box);
            box.Padding = new Thickness(3,8,3,8);
            return Stack(Label(title,13,"Muted",true,6),line);
        }
        void Update()
        {
            int.TryParse(n.Text,out var value);
            int.TryParse(rest.Text,out var gap);
            rest.IsEnabled = value > 1;
            changed(value,gap);
        }
        n.TextChanged += (_,_)=>Update();
        rest.TextChanged += (_,_)=>Update();
        var grid = new UniformGrid { Columns=2 };
        grid.Children.Add(Space(Stepper("Focus rounds",n,99),right:6));
        grid.Children.Add(Space(Stepper("Break (min)",rest,720),left:6));
        return grid;
    }

    static string Breakdown(RoundPlan plan, int total)
    {
        int seconds = plan.FocusSeconds(total);
        if (plan.Rounds == 1) return $"{total} min total";
        int per = seconds / plan.Rounds;
        string length = per % 60 == 0 ? $"{per/60} min" : $"{per/60}m {per%60}s";
        if (seconds % plan.Rounds != 0) length = "≈ " + length;
        int breaks = plan.Rounds-1;
        return $"{plan.Rounds} × {length} focus  ·  {breaks} × {plan.BreakMinutes} min break{(breaks==1 ? "" : "s")}";
    }

    static string PhaseName(Session active) => active.Phase.IsBreak
        ? $"Break · {active.Phase.Round}/{active.Rounds-1}"
        : active.Rounds > 1 ? $"Focus · {active.Phase.Round}/{active.Rounds}" : "Focus";
}
