// How many notices are still on screen.
return Notices.Current?.Panel is { } panel ? panel.Children.Count( x => x.IsValid() ).ToString() : "0";