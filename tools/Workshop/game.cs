return new { text = Game.Scripting.Run<string>( System.IO.File.ReadAllText( @"__CODE__" ) ) };
