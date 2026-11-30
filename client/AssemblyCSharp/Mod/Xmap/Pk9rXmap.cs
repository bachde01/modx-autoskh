using System;

namespace AssemblyCSharp.Mod.Xmap
{
	public class Pk9rXmap
	{
		public static bool IsXmapRunning = false;

		public static bool IsMapTransAsXmap = false;

		public static bool IsShowPanelMapTrans = true;

		public static bool IsUseCapsuleNormal = true;

		public static bool IsUseCapsuleVip = true;

		public static int IdMapCapsuleReturn = -1;

		public static bool Chat(string text)
		{
			if (text == "xmp")
			{
				if (IsXmapRunning)
				{
					XmapController.FinishXmap();
					GameScr.info1.addInfo("Đã huỷ Xmap", 0);
				}
				else
				{
					XmapController.ShowXmapMenu();
				}
			}
			else if (IsGetInfoChat<int>(text, "xmp"))
			{
				if (IsXmapRunning)
				{
					XmapController.FinishXmap();
					GameScr.info1.addInfo("Đã huỷ Xmap", 0);
				}
				else
				{
					XmapController.StartRunToMapId(GetInfoChat<int>(text, "xmp"));
				}
			}
			else if (text == "csb")
			{
				IsUseCapsuleNormal = !IsUseCapsuleNormal;
				GameScr.info1.addInfo("Sử dụng capsule thường Xmap: " + (IsUseCapsuleNormal ? "Bật" : "Tắt"), 0);
			}
			else
			{
				if (!(text == "csdb"))
				{
					return false;
				}
				IsUseCapsuleVip = !IsUseCapsuleVip;
				GameScr.info1.addInfo("Sử dụng capsule đặc biệt Xmap: " + (IsUseCapsuleVip ? "Bật" : "Tắt"), 0);
			}
			return true;
		}

		public static bool HotKeys()
		{
			switch (GameCanvas.keyAsciiPress)
			{
			default:
				return false;
			case 120:
				Chat("xmp");
				break;
			}
			return true;
		}

		public static void Update()
		{
			if (XmapData.Instance().IsLoading)
			{
				XmapData.Instance().Update();
			}
			if (IsXmapRunning)
			{
				XmapController.Update();
			}
		}

		public static void Info(string text)
		{
			if (string.IsNullOrEmpty(text)) return;
			string low = text.ToLower();
			if (low.Contains("chưa thể đến") || low.Contains("không thể vào") ||
				low.Contains("không thể đến") || low.Contains("chưa thể vào") ||
				low.Contains("chưa đủ sức mạnh"))
			{
				XmapController.FinishXmap();
			}
		}

		public static bool XoaTauBay(object obj)
		{
			Teleport teleport = obj as Teleport;
			if (teleport != null && teleport.isMe)
			{
				if (Char.myCharz() != null) Char.myCharz().isTeleport = false;
				Controller.isStopReadMessage = false;
				GameScr.lockTick = 0;
				if (teleport.type == 0)
				{
					Char.ischangingMap = true;
				}
				if (Teleport.vTeleport != null) Teleport.vTeleport.removeElement(teleport);
				return true;
			}
			return false;
		}

		public static void SelectMapTrans(int selected)
		{
			if (IsMapTransAsXmap)
			{
				XmapController.HideInfoDlg();
				if (GameCanvas.panel != null && GameCanvas.panel.mapNames != null && selected >= 0 && selected < GameCanvas.panel.mapNames.Length)
				{
					int idMap = XmapData.GetIdMapFromPanelXmap(GameCanvas.panel.mapNames[selected]);
					if (idMap >= 0) XmapController.StartRunToMapId(idMap);
				}
			}
			else
			{
				XmapController.SaveIdMapCapsuleReturn();
				Service.gI().requestMapSelect(selected);
			}
		}

		public static void ShowPanelMapTrans()
		{
			IsMapTransAsXmap = false;
			if (IsShowPanelMapTrans)
			{
				GameCanvas.panel.setTypeMapTrans();
				GameCanvas.panel.show();
			}
			else
			{
				IsShowPanelMapTrans = true;
			}
		}

		public static void FixBlackScreen()
		{
			Controller.gI().loadCurrMap(0);
			Service.gI().finishLoadMap();
			Char.isLoadingMap = false;
		}

		private static bool IsGetInfoChat<T>(string text, string s)
		{
			if (!text.StartsWith(s))
			{
				return false;
			}
			try
			{
				Convert.ChangeType(text.Substring(s.Length), typeof(T));
			}
			catch
			{
				return false;
			}
			return true;
		}

		private static T GetInfoChat<T>(string text, string s)
		{
			return (T)Convert.ChangeType(text.Substring(s.Length), typeof(T));
		}
	}
}
