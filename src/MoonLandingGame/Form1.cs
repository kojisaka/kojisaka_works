using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MoonLandingGame {
	public partial class Form1 : Form {
		private const String Title = "月着陸船操縦ゲーム";  // タイトル
		private const int WinXSize = 1280;         // ウィンドウX方向サイズ
		private const int WinYSize =  800;         // ウィンドウY方向サイズ
		private const int Interval =   10;         // 計算間隔(ｍ秒)
		private const int MarginX  =  400;         // 着陸船を表示しないX方向の余白
		private const float ModelRealRate = 0.1f;  // 形状用座標から実際への変換倍率
		private (int xS, int yS, int xE, int yE)[] shipShape;  // 着陸船の形状
		private const int GndHighestElev = 400;    // 地表の最高標高
		private const int GndLowestElev  = 780;    // 地表の最低標高
		private const int LandSpotProbStep = 10;   // 地表が着陸地になる確率変更の刻み幅(％)
		private PointF[] gndCtrlPntTbl = new PointF[1000];  // 地表の形状を表す制御点テーブル
		private int[] gndCtrlPntScrIdxTbl;                  // 地表の制御点得点Idxテーブル
		private String[] scrStrTbl = new String[10];  // ポイント文字列テーブル
		private const int msgDispTime = 300;          // メッセージ表示時間
		private const float tchDnVelLim = 1f;         // 接地時に許容される速度の上限
		private const float PowerAccelRate = 0.00002f;  // 推力から加速度への変換倍率
		private const int MaxPower = 500;          // 推力の最大値
		private const int StdPowerStep = 10;       // 計算間隔辺りの推力の標準的増減量
		private int powerStep;                     // 計算間隔辺りの推力の増減量
		private int power;                         // 推力
		private int bankAngle;                     // 傾きの角度
		private int nozzleYPos;                    // 形状用座標での噴射口のY座標
		private const float Gravity = 0.005f;      // 重力加速度(単位は計算間隔の時間)
		private const float StartXVel = 1f;        // 開始速度のX成分
		private float xVel;                        // 速度のX成分
		private float yVel;                        // 速度のY成分
		private float xPos;                        // 位置のX座標
		private float yPos;                        // 位置のY座標
		private int cllpDeg;                       // 崩壊進行度
		private float xPosLimit;                   // 位置のX座標の限界
		private float xDisp;                       // 表示開始X座標
		private int msgDispElapTime;               // メッセージ表示経過時間
		private int score;                    // トータルスコア

		// コンストラクタ
		public Form1() {
			InitializeComponent();
			const String Msg =
				"月着陸船を操縦して着陸スポットに着陸させる。\n\n" +
				"左右の矢印キーを押すと回転する(傾きが変わる)。\n\n" +
				"Ｗキーを押すと推力が増え、Ｓキーを押すと推力が減る。\n\n" +
				"傾いたまま接地したり高速で接地すると破損して失敗となる。\n\n" +
				"ＥＳＣキーを押すとゲームの途中であっても終了する。";
			MessageBox.Show(Msg, "このゲームの遊び方");
			DoubleBuffered = true;
			BackColor = Color.Black;
			ClientSize = new Size(WinXSize, WinYSize);
			Text = Title + "  Score  0 pnt.";
			const int a = 100;
			const int b = (int)(a * (1.41421356f - 1) + 0.5);
			const int n = 190;
			shipShape = new[] {
				( a, b, b, a), ( b, a,-b, a), (-b, a,-a, b), (-a, b,-a,-b),
				(-a,-b,-b,-a), (-b,-a, b,-a), ( b,-a, a,-b), ( a,-b, a, b),
				(-20,-a,-40,a), (20,-a,40,a), (-30,0,30,0),
				(-5,-40,5,-40), (-5,-20,5,-20), (-10,-35,-10,-25), (10,-35,10,-25),
				(-20,30,20,30), (-20,70,20,70), (-20,30,-20,70), (20,30,20,70),
				(-100,100,100,100), (-116,148,116,148),
				(-18,148,-30,n), (18,148,30,n), (-30,190,30,n),
				(-100,100,-150,250), (100,100,150,250),
				(-130,251,-170,251), (130,251,170,251)
			};
			Random rand = new Random();
			gndCtrlPntScrIdxTbl = new int[gndCtrlPntTbl.Length];
			for (int k = 0; k < gndCtrlPntScrIdxTbl.Length; k++) {
				gndCtrlPntScrIdxTbl[k] = -1;
			}
			int lastIdx = gndCtrlPntTbl.Length - 2;
			int i = 0;
			float x = - WinXSize;
			float y = rand.Next(GndHighestElev, (GndLowestElev + 1));
			gndCtrlPntTbl[i].X = x;
			gndCtrlPntTbl[i].Y = y;
			int LandSpotProb = (1 << 5);
			while (i < lastIdx) {
				i++;
				if (i < lastIdx && rand.Next(0, 1000) < LandSpotProb) {
					int d = rand.Next(40, 100);
					x += d;
					y = gndCtrlPntTbl[i - 1].Y;
					gndCtrlPntScrIdxTbl[i] = (105 - d) / 20;
					LandSpotProb = 1;
				} else {
					x += rand.Next(10, 100);
					y = rand.Next(GndHighestElev, (GndLowestElev + 1 - 20));
					float dy = y - gndCtrlPntTbl[i - 1].Y;
					if (dy >= -10) y = Math.Min((y + 20), GndLowestElev);
					LandSpotProb *= 2;
				}
				gndCtrlPntTbl[i].X = x;
				gndCtrlPntTbl[i].Y = y;
				if (lastIdx >= gndCtrlPntTbl.Length - 2 && x > WinXSize) {
					lastIdx = gndCtrlPntTbl.Length - 1 - i;
				}
			}
			xPosLimit = x + WinXSize;
			int j = 0;
			while (i <= gndCtrlPntTbl.Length - 2) {
				gndCtrlPntTbl[i].X = gndCtrlPntTbl[j].X + xPosLimit;
				gndCtrlPntTbl[i].Y = gndCtrlPntTbl[j].Y;
				gndCtrlPntScrIdxTbl[i] = gndCtrlPntScrIdxTbl[j];
				i++; j++;
			}
			gndCtrlPntTbl[i].X = float.MaxValue;
			for (i = 0; i < scrStrTbl.Length; i++) {
				scrStrTbl[i] = (100 << i) + " pnt.";
			}
			nozzleYPos = n + 1;
			InitShip();
			xDisp = 0;
			score = 0;
			timer1.Interval = Interval;
			timer1.Enabled = true;
		}

		// キーが押されたときの処理を行う
		private void Form1_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape ) Close();
			if (e.KeyCode == Keys.Right) {
				bankAngle += 45;
				if (bankAngle >= 360) bankAngle -= 360;
			} else if (e.KeyCode == Keys.Left) {
				bankAngle -= 45;
				if (bankAngle < 0) bankAngle += 360;
			} else if (e.KeyCode == Keys.W) {
				powerStep =   StdPowerStep;
			} else if (e.KeyCode == Keys.S) {
				powerStep = - StdPowerStep;
			}
		}

		// キーが離されたときの処理を行う
		private void Form1_KeyUp(object sender, KeyEventArgs e) {
			if (e.KeyCode == Keys.W || e.KeyCode == Keys.S) {
				powerStep = 0;
			}
		}

		// 定周期タイマーから呼び出されたときの処理を行う
		private void timer1_Tick(object sender, EventArgs e) {
			if (msgDispElapTime > 0) {
				msgDispElapTime++;
				if (msgDispElapTime >= msgDispTime) InitShip();
				return;
			}
			msgDispElapTime = 0;
			power += powerStep;
			if (power < 0) {
				power = 0;
			} else if (power > MaxPower) {
				power = MaxPower;
			}
			double rad = bankAngle * Math.PI / 180;
			float accel = power * PowerAccelRate;
			xVel +=   accel * (float)Math.Sin(rad);
			yVel += - accel * (float)Math.Cos(rad) + Gravity;
			xPos += xVel;
			yPos += yVel;
			if (xPos < 0) {
				xPos  += xPosLimit;
				xDisp += xPosLimit;
			} else if (xPos > xPosLimit) {
				xPos  -= xPosLimit;
				xDisp -= xPosLimit;
			}
			if (xPos < xDisp + MarginX) {
				xDisp = xPos - MarginX;
			} else if (xPos > xDisp + (WinXSize - MarginX)) {
				xDisp = xPos - (WinXSize - MarginX);
			}
			if (cllpDeg <= 0) {
				int iLandSpot;
				if (! IsItTchGnd(xPos, yPos, bankAngle, out iLandSpot)) {
				} else if (iLandSpot > 0) {
					score += (100 << gndCtrlPntScrIdxTbl[iLandSpot]);
					Text = Title + "  Score  " + score + " pnt.";
					msgDispElapTime = 1;
					power = 0;
				} else {
					cllpDeg = 0x0F;
				}
			} else if (cllpDeg < 0x400) {
				cllpDeg += 0x10;
			} else {
				InitShip();
			}
			Invalidate();
		}

		// Windows から描画が要求されたときの処理を行う
		private void Form1_Paint(object sender, PaintEventArgs e) {
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.Clear(Color.Black);
			g.FillRectangle(Brushes.Black, xPos-20, yPos-20, 41, 41);
			DrawShip(g, xPos, yPos, bankAngle);
			DrawGround(g);
			if (msgDispElapTime > 0) {
				Font font = new Font(Font.FontFamily, 48f);
				float x = WinXSize / 2 - 48 * 3;
				float y = WinYSize / 4;
				g.DrawString("Success !", font, Brushes.White, new PointF(x, y));
			}
		}

		// 着陸船を初期化する
		private void InitShip() {
			bankAngle = 270;
			powerStep = 0;
			power = MaxPower / 5;
			xVel = StartXVel;
			yVel = 0;
			xPos = 0;
			yPos = 20;
			cllpDeg = 0;
			msgDispElapTime = 0;
		}

		// 地表に触れているか判定する
		private bool IsItTchGnd(float x, float y, int ang, out int idxLandSpot) {
			idxLandSpot = 0;
			double rad = ang * Math.PI / 180;
			float rSin = ModelRealRate * (float)Math.Sin(rad);
			float rCos = ModelRealRate * (float)Math.Cos(rad);
			int numOfLines = shipShape.Length;
			bool tchGndFlg = false;
			float[, ] uFootTbl = new float[2, 2];
			float uS, vS, uE, vE;
			for (int idxShip = 0; idxShip < numOfLines; idxShip++) {
				(int xS, int yS, int xE, int yE) l = shipShape[idxShip];
				convCoordToWorld(rSin, rCos, x, y, l.xS, l.yS, out uS, out vS);
				convCoordToWorld(rSin, rCos, x, y, l.xE, l.yE, out uE, out vE);
				if (idxShip >= numOfLines - 2) {
					uFootTbl[idxShip - (numOfLines - 2), 0] = uS;
					uFootTbl[idxShip - (numOfLines - 2), 1] = uE;
				}
				int iE;
				if (IsBelowGndLvl(uS, uE, vS, vE, out iE)) {
					if (idxShip < numOfLines - 4) return true;
					if (iE > 0 && gndCtrlPntScrIdxTbl[iE] < 0) return true;
					if (bankAngle != 0) return true;
					if (xVel < - tchDnVelLim || xVel > tchDnVelLim ||
						yVel > tchDnVelLim                           ) return true;
					tchGndFlg = true;
				}
			}
			if (! tchGndFlg) return false;
			int i = 1;
			while (gndCtrlPntScrIdxTbl[i] < 0 ||
				   gndCtrlPntTbl[i].X <= uFootTbl[0, 0]) i++;
			float xS = gndCtrlPntTbl[i - 1].X;
			float xE = gndCtrlPntTbl[i    ].X;
			if ((uFootTbl[0, 0] < xS || xE <= uFootTbl[0, 0]) &&
				(uFootTbl[0, 1] < xS || xE <= uFootTbl[0, 1])   ) return true;
			if ((uFootTbl[1, 0] < xS || xE <= uFootTbl[1, 0]) &&
				(uFootTbl[1, 1] < xS || xE <= uFootTbl[1, 1])   ) return true;
			idxLandSpot = i;
			return true;
		}

		// 着陸船を描く
		private void DrawShip(Graphics g, float x, float y, int ang) {
			if (cllpDeg > 0xFF) return;
			double rad = ang * Math.PI / 180;
			float rCos = ModelRealRate * (float)Math.Cos(rad);
			float rSin = ModelRealRate * (float)Math.Sin(rad);
			float uS, vS, uE, vE;
			foreach ((int xS, int yS, int xE, int yE) l in shipShape) {
				convCoordToWorld(rSin, rCos, x, y, l.xS, l.yS, out uS, out vS);
				convCoordToWorld(rSin, rCos, x, y, l.xE, l.yE, out uE, out vE);
				g.DrawLine(Pens.White, (uS - xDisp), vS, (uE - xDisp), vE);
			}
			int t = DateTime.Now.Millisecond % 101;
			int postFluctPower = power * (350 + t) / 400;
			const int maxShift = 50;
			for (int shift = maxShift; shift >= 0; shift--) {
				int rate = 100 - 100 * shift / maxShift;
				int brg = 0xF0 * rate / 100;
				Pen pen = new Pen(Color.FromArgb(255, brg, brg, brg));
				int yS = nozzleYPos + postFluctPower * (200 - rate * 5) / 700;
				int yE = nozzleYPos + postFluctPower * (200 + rate * 5) / 700;
				if (yS < nozzleYPos) yS = nozzleYPos;
				int shf = shift;
				while (true) {
					convCoordToWorld(rSin, rCos, x, y, shf, yS, out uS, out vS);
					convCoordToWorld(rSin, rCos, x, y, shf, yE, out uE, out vE);
					int iE;
					if (! IsBelowGndLvl(uS, uE, vS, vE, out iE)) {
						g.DrawLine(pen, (uS - xDisp), vS, (uE - xDisp), vE);
					} else if (iE > 0) {
						float du = uE - uS;
						float dv = vE - vS;
						float sx = gndCtrlPntTbl[iE - 1].X;
						float sy = gndCtrlPntTbl[iE - 1].Y;
						float dx = gndCtrlPntTbl[iE].X - sx;
						float dy = gndCtrlPntTbl[iE].Y - sy;
						float crsMltGnd = dy * sx - dx * sy;
						float crsMltFir = dv * uS - du * vS;
						float det       = dy * du - dv * dx;
						float u = (crsMltGnd * du - crsMltFir * dx) / det;
						float v = (crsMltGnd * dv - crsMltFir * dy) / det;
						g.DrawLine(pen, (uS - xDisp), vS, (u - xDisp), v);
					}
					if (shf <= 0) break;
					shf = - shf;
				}
			}
			if (cllpDeg > 0) {
				int rL = cllpDeg / 2;
				for (int r = rL; r > 0; r--) {
					int brg = (rL + 1 - r) * 0xFF / rL;
					SolidBrush br = new SolidBrush(Color.FromArgb(255, brg, brg, brg));
					g.FillEllipse(br, (x - xDisp - r), (y - r), (r * 2 + 1), (r * 2 + 1));
				}
			}
		}

		// 地表を描く
		private void DrawGround(Graphics g) {
			for (int i = 1; i < gndCtrlPntTbl.Length - 1; i++) {
				PointF s = gndCtrlPntTbl[i - 1];
				PointF e = gndCtrlPntTbl[i];
				int idx = gndCtrlPntScrIdxTbl[i];
				if (idx < 0) {
					g.DrawLine(Pens.White, (s.X - xDisp), s.Y, (e.X - xDisp), e.Y);
				} else {
					float d = e.X - s.X;
					g.FillRectangle(Brushes.White, (s.X - xDisp), e.Y, (d + 1), 3);
					float x = (s.X + e.X) / 2 - xDisp - 20;
					float y = e.Y + 6;
					g.DrawString(scrStrTbl[idx], Font, Brushes.White, new PointF(x, y));
				}
			}
		}

		// 線分が地表より下に食い込んでるか判定する
		private bool IsBelowGndLvl(float uS, float uE, float vS, float vE, out int idxE) {
			idxE = 0;
			bool rvrsFlg = false;
			if (uS > uE) {
				float u = uS; uS = uE; uE = u;
				float v = vS; vS = vE; vE = v;
				rvrsFlg = true;
			}
			int lastNgIdx = 0;
			int i = 1;
			while (gndCtrlPntTbl[i].X <= uS) i++;
			if (gndCtrlPntTbl[i].X == float.MaxValue) return false;
			PointF s = gndCtrlPntTbl[i - 1];
			PointF e = gndCtrlPntTbl[i];
			if ((vS - s.Y) * (e.X - s.X) >= (uS - s.X) * (e.Y - s.Y)) {
				if (! rvrsFlg) return true;
				lastNgIdx = i;
			}
			while (gndCtrlPntTbl[i].X <= uE) {
				e = gndCtrlPntTbl[i];
				if ((e.Y - vS) * (uE - uS) <= (vE - vS) * (e.X - uS)) {
					if (! rvrsFlg) { idxE = i; return true; }
					lastNgIdx = i + 1;
				}
				i++;
			}
			if (gndCtrlPntTbl[i].X == float.MaxValue) return false;
			s = gndCtrlPntTbl[i - 1];
			e = gndCtrlPntTbl[i];
			if ((vE - s.Y) * (e.X - s.X) >= (uE - s.X) * (e.Y - s.Y)) {
				if (! rvrsFlg) { idxE = i; return true; }
				return true;
			}
			if (rvrsFlg && lastNgIdx > 0) {
				idxE = lastNgIdx;
				return true;
			}
			return false;
		}

		// 座標の一次変換を行う
		private void convCoordToWorld(float rSin, float rCos, float uB, float vB,
											int x, int y, out float u, out float v) {
			u = uB + (int)(x * rCos - y * rSin + 0x10000 + 0.5) - 0x10000;
			v = vB + (int)(x * rSin + y * rCos + 0x10000 + 0.5) - 0x10000;
		}
	}
}
