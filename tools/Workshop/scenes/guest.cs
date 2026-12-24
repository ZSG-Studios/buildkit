return Connection.All.Any( x => x != me && Player.FindForConnection( x ).IsValid() ) ? "here" : "waiting";
