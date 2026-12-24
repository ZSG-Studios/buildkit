player.GetComponent<PlayerInventory>().SetToolMode( "__TOOL__" );
return HeldTool() is null ? "FAILED the tool is not out" : "ok";
