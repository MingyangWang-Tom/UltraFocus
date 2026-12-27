using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Planner = UltraFocus.Core.Calendar;

namespace UltraFocus;

public partial class Shell
{
    bool agenda;
    double? weekScroll;
    Action? refreshNow;
    const double Hour = 56;
    static DateOnly Monday(DateOnly date)=>date.AddDays(-((int)date.DayOfWeek+6)%7);

    void RemoveSchedule(Schedule edit)
    {
        string question=edit.Days==0?"Remove this session?":"Remove every occurrence of this weekly schedule?";
        if (MessageBox.Show(this,question,"UltraFocus",MessageBoxButton.YesNo,MessageBoxImage.Question,
            MessageBoxResult.No)==MessageBoxResult.Yes)
            Send(new("deleteSchedule",edit.Id),()=>editingSchedule=null);
    }

    void NewSlot(DateTime local)
    {
        var p=Current();
        int total=new RoundPlan(p.Rounds,p.BreakMinutes).TotalMinutes(p.Minutes);
        EditSchedule(new Schedule(Guid.NewGuid(),p.Id,DateOnly.FromDateTime(local),
            new TimeOnly(local.Hour,local.Minute),0,total,p.Rounds,p.BreakMinutes));
    }

    FrameworkElement SchedulePage()
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var monday=Monday(today).AddDays(week*7);
        void Go(int target) {week=target; weekScroll=null; Draw();}
        Button View(string label,bool list)
        {
            var button=Button(label,()=>{agenda=list; Draw();});
            if(agenda==list){button.Background=B("Tint");button.Foreground=B("Accent");}
            return button;
        }
        var add=Button("+  Session",()=>
        {
            var now=DateTime.Now;
            var start=now.Date.AddMinutes(15*(1+(int)now.TimeOfDay.TotalMinutes/15));
            if(week!=0) start=monday.ToDateTime(new(9,0));
            NewSlot(start);
        },true);
        var toolbar=Pair(Row(View("Week",false),Space(View("Agenda",true),left:5)),
            Row(Space(ClockChoice(_=>Draw()),right:10),add));
        var period=Pair(Label($"{monday:MMM d} – {monday.AddDays(6):MMM d, yyyy}",18,"Ink",true),
            Row(Button("‹",()=>Go(week-1)),Space(Button("Today",()=>Go(0)),left:5),Space(Button("›",()=>Go(week+1)),left:5)));
        var content=Stack(toolbar,Space(period,14,0,12),agenda?Agenda(monday):WeekView(monday));
        var surface=new Grid {ClipToBounds=true};
        surface.Children.Add(content);
        if(editingSchedule!=null)
        {
            content.IsEnabled=false;
            content.Opacity=.45;
            surface.Children.Add(new Border {Background=ColorOf("#300F1530"),CornerRadius=new CornerRadius(15)});
            var editor=ScheduleEditor(editingSchedule);
            surface.Children.Add(editor);
            if (IsVisible && SystemParameters.ClientAreaAnimation)
            {
                var slide=new TranslateTransform();
                editor.RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(70,0,TimeSpan.FromMilliseconds(170)));
            }
        }
        return Card(surface,16);
    }

    FrameworkElement Agenda(DateOnly monday)
    {
        var rows=Stack();
        for(int d=0;d<7;d++)
        {
            var date=monday.AddDays(d);
            var entries=data.Schedules.Where(x=>x.On(date)).OrderBy(x=>x.Time).ToList();
            rows.Children.Add(Space(Label(date.ToString("dddd, MMM d"),14,
                date==DateOnly.FromDateTime(DateTime.Today)?"Accent":"Muted",true),top:14,bottom:8));
            if(entries.Count==0)
            {
                var plus=Button("+  Plan a session",()=>NewSlot(date.ToDateTime(new(9,0))));
                plus.HorizontalAlignment=HorizontalAlignment.Left;
                plus.Background=Brushes.Transparent;
                plus.Foreground=B("Muted");
                rows.Children.Add(plus);
            }
            foreach(var entry in entries)
            {
                var p=data.Profiles.Single(x=>x.Id==entry.ProfileId);
                var title=Label(entry.Intention??p.Name,15,"Ink",true);
                var timing=TimeRange(entry)+"   ·   "+Breakdown(new(entry.Rounds,entry.BreakMinutes),entry.Minutes);
                var detail=Stack(title,Label(timing+(entry.Days==0?"":"   ·   Weekly"),13,"Muted"));
                var item=new DockPanel();
                item.Children.Add(Space(ProfileIcon(p),right:10));
                item.Children.Add(detail);
                var edit=Button("Edit",()=>EditSchedule(entry with {Date=date}));
                edit.ToolTip="Edit "+TimeRange(entry);
                rows.Children.Add(Space(Card(Pair(item,Row(edit,Space(Button("Remove",()=>RemoveSchedule(entry)),left:6))),10,"Soft",10),bottom:6));
            }
        }
        return rows;
    }

    FrameworkElement WeekView(DateOnly monday)
    {
        const double axis=65;
        var now=DateTime.Now;
        var header=new UniformGrid {Columns=7};
        var days=new Grid {Height=24*Hour,Background=B("Surface"),ClipToBounds=true};
        var labels=new Grid {Width=axis,Height=days.Height};
        var body=new DockPanel();
        body.Children.Add(labels);
        body.Children.Add(days);
        for(int h=0;h<24;h++)
        {
            var time=Label(clockFormat.Format(new TimeOnly(h,0)),11,"Muted");
            time.VerticalAlignment=VerticalAlignment.Top;
            labels.Children.Add(Space(time,top:h*Hour));
            days.Children.Add(new Border {BorderBrush=B("Line"),BorderThickness=new Thickness(0,1,0,0),
                VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,h*Hour,0,0),IsHitTestVisible=false});
        }
        var columns=new UniformGrid {Columns=7};
        days.Children.Add(columns);
        int firstHour=24;
        var nowLine=new Border {Height=2, Background=B("Bad"),VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        for(int i=0;i<7;i++)
        {
            var date=monday.AddDays(i);
            bool today=date==DateOnly.FromDateTime(now);
            var dayButton=Button(date.ToString("ddd d"),()=>NewSlot(date.ToDateTime(new(9,0))));
            dayButton.ToolTip="Plan a session on "+date.ToString("D");
            dayButton.Padding=new Thickness(0,8,0,8);
            dayButton.Background=today?B("Tint"):Brushes.Transparent;
            dayButton.Foreground=today?B("Accent"):B("Muted");
            header.Children.Add(dayButton);

            var lane=new Grid {Background=Brushes.Transparent,ClipToBounds=true};
            lane.Children.Add(new Border {BorderBrush=B("Line"),BorderThickness=new Thickness(1,0,0,0),IsHitTestVisible=false});
            columns.Children.Add(lane);
            lane.MouseLeftButtonDown+=(_,e)=>
            {
                if (e.Source!=lane) return;
                var y=e.GetPosition(lane).Y;
                NewSlot(date.ToDateTime(TimeOnly.MinValue).AddMinutes(Math.Clamp((int)(y*4/Hour),0,95)*15));
                e.Handled=true;
            };
            foreach (var s in data.Schedules)
            {
                int minute=s.Time.Hour*60+s.Time.Minute;
                void AddPart(DateOnly source,int offset,int length)
                {
                    if (source==date) firstHour=Math.Min(firstHour,offset/60);
                    var block=EventBlock(s,source,source!=date,days,offset,length);
                    lane.Children.Add(block);
                }
                if(s.On(date)) AddPart(date,minute,Math.Min(1440-minute,s.Minutes));
                if(minute+s.Minutes>1440 && s.On(date.AddDays(-1)))
                    AddPart(date.AddDays(-1),0,minute+s.Minutes-1440);
            }
            if (today)
            {
                lane.Children.Add(nowLine);
                refreshNow=()=>
                {
                    var instant=DateTime.Now;
                    nowLine.Visibility=DateOnly.FromDateTime(instant)==date?Visibility.Visible:Visibility.Hidden;
                    nowLine.Margin=new Thickness(0,instant.TimeOfDay.TotalHours*Hour,0,0);
                };
                refreshNow();
            }
        }
        var scroller=new ScrollViewer {Content=body,Height=375,VerticalScrollBarVisibility=ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false};
        double target=weekScroll??(firstHour==24?Math.Clamp(now.Hour-2,0,17):Math.Max(0,firstHour-.5))*Hour;
        scroller.ScrollToVerticalOffset(target);
        scroller.ScrollChanged+=(_,_)=>weekScroll=scroller.VerticalOffset;
        var grid=Stack(Space(header,0,SystemParameters.VerticalScrollBarWidth,6,axis),scroller);
        grid.MinWidth=axis+SystemParameters.VerticalScrollBarWidth+7*94;
        var viewport=new ScrollViewer {Content=grid,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        return Stack(viewport,Space(Label("Click an empty slot to add a session. Drag a block to move it or its edges to resize.",12,"Muted"),top:10));
    }

    Button EventBlock(Schedule entry,DateOnly date,bool continued,Grid days,int offset,int length)
    {
        var profile=data.Profiles.Single(x=>x.Id==entry.ProfileId);
        entry=entry with {Date=date};
        var block=Button("Edit",()=>EditSchedule(entry));
        block.VerticalAlignment=VerticalAlignment.Top;
        block.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        block.Height=Math.Max(12,length*Hour/60-2);
        block.Padding=new Thickness(3,0,3,0);
        block.Margin=new Thickness(2,offset*Hour/60+1,1,0);
        block.ToolTip="Edit "+profile.Name+" · "+TimeRange(entry);
        AutomationProperties.SetName(block,(string)block.ToolTip);
        block.Background=Tone(profile,true);
        block.BorderBrush=Tone(profile);
        block.BorderThickness=new Thickness(3,0,0,0);
        var title=Label(profile.Name,13,"Ink",true);
        title.TextTrimming=TextTrimming.CharacterEllipsis;
        title.TextWrapping=TextWrapping.NoWrap;
        var range=Label(clockFormat.Range(entry),11,"Ink",true);
        range.Foreground=Tone(profile);
        range.TextWrapping=TextWrapping.NoWrap;
        var detail=Stack();
        if (block.Height>=40) detail.Children.Add(title);
        detail.Children.Add(new Viewbox {Child=range,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left});
        if(entry.EndTime<entry.Time && block.Height>=47)
            detail.Children.Add(Label(continued?"From yesterday":"+1 day",11,"Muted"));
        if (entry.Intention!=null && block.Height>=88)
        {
            var goal=Label(entry.Intention,12,"Muted");
            goal.MaxHeight=32;
            goal.TextTrimming=TextTrimming.CharacterEllipsis;
            detail.Children.Add(Space(goal,top:5));
        }
        block.Content=detail;
        AttachDrag(block,entry,date,days,offset,length);
        return block;
    }

    void AttachDrag(Button block,Schedule rule,DateOnly occurrence,Grid grid,int offset,int length)
    {
        Point? origin=null;
        var mode=CalendarChange.Move;
        var ghost=Card(Label(""),9,"Surface",9);
        ghost.HorizontalAlignment=HorizontalAlignment.Left;
        ghost.VerticalAlignment=VerticalAlignment.Top;
        ghost.IsHitTestVisible=false;
        Schedule? proposed=null;
        string? problem=null;
        CalendarChange Handle(double y)
        {
            double edge=Math.Min(6,block.ActualHeight/4);
            if (y<=edge && offset==rule.Time.Hour*60+rule.Time.Minute) return CalendarChange.Start;
            if (y>=block.ActualHeight-edge && offset+length==(rule.Time.Hour*60+rule.Time.Minute-1+rule.Minutes)%1440+1)
                return CalendarChange.End;
            return CalendarChange.Move;
        }
        void Reset()
        {
            grid.Children.Remove(ghost);
            origin=null;
            block.Opacity=1;
            block.ReleaseMouseCapture();
        }
        block.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            mode=Handle(e.GetPosition(block).Y);
            origin=e.GetPosition(grid);
            block.CaptureMouse();
            block.Focus();
            e.Handled=true;
        };
        block.PreviewMouseMove+=(_,e)=>
        {
            if (origin==null)
            {
                block.Cursor=Handle(e.GetPosition(block).Y)==CalendarChange.Move ? Cursors.Hand : Cursors.SizeNS;
                return;
            }
            var pos=e.GetPosition(grid);
            var delta=pos-origin.Value;
            if (delta.Length<5 && ghost.Parent==null) return;
            if (ghost.Parent==null) {grid.Children.Add(ghost);block.Opacity=.55;}
            double width=grid.ActualWidth/7;
            int shift=Math.Clamp((int)(pos.X/width),0,6)-(int)(origin.Value.X/width);
            int minutes=(int)Math.Round(delta.Y*4/Hour)*15;
            try
            {
                proposed=Planner.Propose(rule,occurrence,mode,shift,minutes);
                problem=null;
                ghost.Child=Label($"{proposed.Date:ddd} · {TimeRange(proposed)}",13,"Accent",true);
            }
            catch(ArgumentException ex)
            {
                proposed=null;problem=ex.Message;
                ghost.Child=Label(problem,13,"Bad");
            }
            ghost.Margin=new Thickness(Math.Clamp(pos.X+8,0,grid.ActualWidth-280),Math.Max(0,pos.Y-48),0,0);
        };
        block.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            if (origin==null) return;
            bool dragged=ghost.Parent!=null;
            Reset();
            e.Handled=true;
            if (!dragged) EditSchedule(rule);
            else if(proposed!=null) EditSchedule(proposed);
            else Notice(problem??"Choose another time.");
        };
        block.LostMouseCapture+=(_,_)=>{if (origin!=null)Reset();};
        block.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape && origin!=null){Reset();e.Handled=true;}};
    }
}
