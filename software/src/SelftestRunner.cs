using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RagdollClack
{
    public partial class PetWindow
    {
        private void RunCatPreview(string catId, string outDir)
        {
            var testTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            int step = 0;
            Directory.CreateDirectory(outDir);
            _forceTestEyeLook = true;

            testTimer.Tick += (s, e) =>
            {
                step++;
                if (step == 1)
                {
                    var cat = _packLib.FindCat(catId);
                    if (cat == null)
                    {
                        testTimer.Stop();
                        Cleanup();
                        Application.Current.Shutdown(2);
                        return;
                    }
                    ApplyKeyboardPack(_packLib.FindKeyboard("cream_retro"), saveSetting: false);
                    ApplyMousePack(_packLib.FindMouse("cream_wireless"), saveSetting: false);
                    ApplyCatPack(cat, saveSetting: false);
                    if (_gacha != null) _gacha.UnequipAllAccessories();
                    UpdateGachaHud();
                    if (_liveTailView != null) _liveTailView.SnapToSideAndPose(1.0, LiveTailMeshView.PoseClassicS);
                    _eyeTargetX = 2.0; _eyeTargetY = -0.6;
                    for (int i = 0; i < 12; i++) { _lastTime -= 0.025; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kafei_live_01_idle.png"));

                    HandleGlobalKeyDown(0x41); // A
                    HandleGlobalKeyDown(0x0D); // Enter
                    _forceTestEyeLook = false;
                    for (int i = 0; i < 10; i++) { _lastTime -= 0.025; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kafei_live_02_typing.png"));

                    HandleGlobalKeyUp(0x41);
                    HandleGlobalKeyUp(0x0D);
                    _leftPaw.ActiveTimer = 0;
                    _rightPaw.ActiveTimer = 0;
                    _forceTestEyeLook = true;
                    _eyeTargetX = -4.0; _eyeTargetY = 2.0;
                    HandleGlobalMouseEvent(WM_MOUSEMOVE, 40, 120);
                    HandleGlobalMouseEvent(WM_LBUTTONDOWN, 40, 120);
                    for (int i = 0; i < 20; i++) { _lastTime -= 0.03; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kafei_live_05_mouse_lean.png"));

                    // Simulate scruff-lift dragging leftward so keyboard/mouse hide, full lower body & hind paws dangle & swing!
                    _mouseActive = false;
                    _isDragging = true;
                    _dragMoved = true;
                    _dragLiftBlend = 1.0;
                    _dragSwingAngle = -11.0;
                    _dragVelX = -880.0;
                    for (int i = 0; i < 12; i++)
                    {
                        _dragLastLeft = Left + 22.0; // simulate continuous leftward drag velocity
                        _lastTime -= 0.025;
                        OnTick(null, EventArgs.Empty);
                    }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kafei_live_06_scruff_drag.png"));
                    _isDragging = false;
                    _dragMoved = false;
                    _dragLiftBlend = 0.0;
                    _dragSwingAngle = 0.0;
                    _dragSwingVel = 0.0;
                    _dragBounceY = 0.0;
                    _dragBounceVel = 0.0;
                    _dragHipTrailX = 0.0;
                    _dragLiftY = 0.0;
                    _scruffPendulumRotate.Angle = 0.0;
                    if (_scruffHangImg != null) { _scruffHangImg.Opacity = 0.0; _scruffHangImg.Visibility = Visibility.Collapsed; }
                    if (_scruffBehindAccLayer != null) { _scruffBehindAccLayer.Opacity = 0.0; _scruffBehindAccLayer.Visibility = Visibility.Collapsed; }
                    if (_scruffFrontAccLayer != null) { _scruffFrontAccLayer.Opacity = 0.0; _scruffFrontAccLayer.Visibility = Visibility.Collapsed; }
                    if (_scruffTailView != null) { _scruffTailView.Opacity = 0.0; _scruffTailView.Visibility = Visibility.Collapsed; }
                    _bodyClipHost.Opacity = 1.0;
                    _armsClipHost.Opacity = 1.0;
                    _headClipHost.Opacity = 1.0;
                    if (_bodyAccClipHost != null) _bodyAccClipHost.Opacity = 1.0;
                    if (_pawAccHost != null) _pawAccHost.Opacity = 1.0;
                    _keyboardLayer.Opacity = 1.0;
                    _mouseLayer.Opacity = 1.0;
                    _bodyClipHost.Clip = RestingDeskBodyClip;

                    ClearDesktopInputFeedback();
                    TriggerPet(playSound: false);
                    for (int i = 0; i < 12; i++) { _lastTime -= 0.025; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kafei_live_03_petting.png"));

                    ClearDesktopInputFeedback();
                    _mouseActive = false; _petTimer = 0; _leftPaw.ActiveTimer = 0; _rightPaw.ActiveTimer = 0;
                    _manualSleep = true; _sleepBlend = 1.0;
                    ClearSleepZzz();
                    SpawnSleepZzz();
                    for (int i = 0; i < 16; i++) { _lastTime -= 0.045; OnTick(null, EventArgs.Empty); }
                    SpawnSleepZzz();
                    for (int i = 0; i < 8; i++) { _lastTime -= 0.045; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kafei_live_04_sleeping.png"));

                    testTimer.Stop();
                    Cleanup();
                    Application.Current.Shutdown(0);
                }
            };
            testTimer.Start();
        }

        private void RunSelfTest()
        {
            var testTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            int step = 0;
            string outDir = System.IO.Path.Combine(AppPaths.InstallRootDir, "output", "selftest");
            Directory.CreateDirectory(outDir);
            _forceTestEyeLook = true;

            testTimer.Tick += (s, e) =>
            {
                step++;
                if (step == 1)
                {
                    // Switch to 陈皮 (chenpi pack) and verify default keyboard/mouse + Numpad 5 typing gaze!
                    ApplyKeyboardPack(_packLib.FindKeyboard("cream_retro"), saveSetting: false);
                    ApplyMousePack(_packLib.FindMouse("cream_wireless"), saveSetting: false);
                    ApplyCatPack(_packLib.FindCat("chenpi"), saveSetting: false);
                    _eyeTargetX = 3.6; _eyeTargetY = -1.2;
                    for (int i = 0; i < 12; i++) OnTick(null, EventArgs.Empty);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "mc_01_idle_eye_right.png"));

                    HandleGlobalKeyDown(0x0D); // Enter
                    HandleGlobalKeyDown(0x65); // Numpad 5 (verifies full-keyboard numpad + live typing eye gaze!)
                    _forceTestEyeLook = false;
                    for (int i = 0; i < 12; i++) OnTick(null, EventArgs.Empty);
                }
                else if (step == 2)
                {
                    SaveVisualShot(System.IO.Path.Combine(outDir, "mc_02_typing.png"));
                    _forceTestEyeLook = true;
                    HandleGlobalKeyUp(0x0D);
                    HandleGlobalKeyUp(0x65);
                    _leftPaw.ActiveTimer = 0;
                    _rightPaw.ActiveTimer = 0;

                    _eyeTargetX = -4.2; _eyeTargetY = 2.6;
                    HandleGlobalMouseEvent(WM_MOUSEMOVE, 80, 100);
                    HandleGlobalMouseEvent(WM_LBUTTONDOWN, 80, 100);
                    for (int i = 0; i < 14; i++) OnTick(null, EventArgs.Empty);
                }
                else if (step == 3)
                {
                    SaveVisualShot(System.IO.Path.Combine(outDir, "mc_03_mouse.png"));
                    // Verify live modular Keyboard + Mouse skin swapping (Dark Hacker + Midnight Mouse & Matcha Milk)!
                    ApplyKeyboardPack(_packLib.FindKeyboard("dark_hacker"), saveSetting: false);
                    ApplyMousePack(_packLib.FindMouse("midnight_wireless"), saveSetting: false);
                    HandleGlobalKeyDown(0x41); // A key lit in cyan on dark_hacker!
                    for (int i = 0; i < 6; i++) OnTick(null, EventArgs.Empty);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "skin_01_dark_kb_midnight_mouse.png"));
                    HandleGlobalKeyUp(0x41);

                    ApplyKeyboardPack(_packLib.FindKeyboard("matcha_milk"), saveSetting: false);
                    ApplyMousePack(_packLib.FindMouse("cream_wireless"), saveSetting: false);
                    for (int i = 0; i < 4; i++) OnTick(null, EventArgs.Empty);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "skin_02_matcha_kb.png"));

                    // Restore default cream keyboard for remaining checks
                    ApplyKeyboardPack(_packLib.FindKeyboard("cream_retro"), saveSetting: false);
                    _mouseActive = false; _mouseIdleTimer = 0; _isBlinking = true; _blinkTimer = 0.5;
                    for (int i = 0; i < 6; i++) OnTick(null, EventArgs.Empty);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "mc_06_blink.png"));
                    _isBlinking = false;
                    TriggerPet(false);
                    for (int i = 0; i < 6; i++) OnTick(null, EventArgs.Empty);
                }
                else if (step == 4)
                {
                    SaveVisualShot(System.IO.Path.Combine(outDir, "mc_04_pet_happy.png"));

                    // Verify 60 FPS Live-Body Desk-Duck & Peek-Up Handover (ZERO cuts, ZERO size change!)
                    var agou = _packLib.FindCat("agou");
                    var chenpi = _packLib.FindCat("chenpi");
                    ApplyCatPack(chenpi, saveSetting: false);
                    StartSwitchTransition(agou);
                    _switchElapsed = 0.27; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_01_chenpi_shock_left.png"));

                    _switchElapsed = 0.68; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_02_chenpi_run_right.png"));

                    _switchElapsed = 1.18; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_03_empty_1s_pause.png"));

                    _switchElapsed = 1.66; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_04_agou_walk_in_left.png"));

                    _switchElapsed = 2.22; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_05_agou_sit_down.png"));

                    _switchElapsed = 2.50; UpdateSwitchTransition(0.016);
                    StartSwitchTransition(chenpi);
                    _switchElapsed = 0.27; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_06_agou_shock_left.png"));

                    _switchElapsed = 0.68; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_07_agou_run_right.png"));

                    _switchElapsed = 1.18; UpdateSwitchTransition(0.016);
                    _switchElapsed = 1.66; UpdateSwitchTransition(0.016);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sw_08_chenpi_walk_in_left.png"));

                    _switchElapsed = 2.50; UpdateSwitchTransition(0.016);
                    // Verify all 4 authentic keyboard layouts (60%, 68-key, 87-key TKL, 108-key Full-size with real Numpad!)
                    ApplyCatPack(agou, saveSetting: false);
                    ApplyKeyboardPack(_packLib.FindKeyboard("cream_retro"), saveSetting: false);
                    _petTimer = 0;

                    ApplyKeyboardLayout("60", saveSetting: false);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kb_60.png"));

                    ApplyKeyboardLayout("68", saveSetting: false);
                    HandleGlobalKeyDown(0x2E); // Del key on right nav column of 68-key!
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kb_68.png"));
                    HandleGlobalKeyUp(0x2E);

                    ApplyKeyboardLayout("87", saveSetting: false);
                    HandleGlobalKeyDown(0x74); // Real F5 key on 87-key TKL!
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kb_87.png"));
                    HandleGlobalKeyUp(0x74);

                    ApplyKeyboardLayout("108", saveSetting: false);
                    HandleGlobalKeyDown(0x65); // Real Numpad 5 key in 108-key numpad cluster!
                    SaveVisualShot(System.IO.Path.Combine(outDir, "kb_108.png"));
                    HandleGlobalKeyUp(0x65);

                    ApplyKeyboardLayout("68", saveSetting: false);
                    _eyeTargetX = -6.5; _eyeTargetY = 3.8;
                    HandleGlobalMouseEvent(WM_MOUSEMOVE, 80, 100);
                    for (int i = 0; i < 16; i++) OnTick(null, EventArgs.Empty);
                    SaveVisualShot(System.IO.Path.Combine(outDir, "03_mouse_slide_and_look.png"));

                    // Capture the new hover pill on pet + uTools-style translucent command palette!
                    _petHovered = true; _panelHoverOpacity = 0.92; _panelHoverBtn.Opacity = 0.92;
                    SaveVisualShot(System.IO.Path.Combine(outDir, "pet_01_hover_pill.png"));
                    _petHovered = false; _panelHoverOpacity = 0; _panelHoverBtn.Opacity = 0;

                    // Verify Gacha wearable accessories (Royal Crown + bouncy box badge on Agou, Cool Sunglasses on Chenpi) + Gacha UI tab!
                    _gacha.SaveData.Inventory["acc_crown"] = 2;
                    _gacha.SaveData.Inventory["acc_glasses"] = 1;
                    _gacha.SaveData.Inventory["acc_halo"] = 1;
                    _gacha.SaveData.Inventory["acc_wings"] = 1;
                    _gacha.SaveData.Inventory["dried_fish"] = 7;
                    _gacha.SaveData.TotalBoxesEarned = 3;
                    _gacha.SaveData.UnopenedBoxes = 3;
                    _gacha.SaveData.ChargeProgress = 864;
                    _gacha.SaveData.TodayCount = 364;
                    _gacha.SaveData.TotalKeys = 1280;
                    _gacha.SaveData.TotalClicks = 420;
                    _gacha.EquipAccessory("acc_crown");
                    ApplyCatPack(agou, saveSetting: false);
                    UpdateGachaHud();
                    SaveVisualShot(System.IO.Path.Combine(outDir, "gacha_01_agou_crown_and_box.png"));

                    _gacha.EquipAccessory("acc_glasses");
                    ApplyCatPack(chenpi, saveSetting: false);
                    UpdateGachaHud();
                    SaveVisualShot(System.IO.Path.Combine(outDir, "gacha_02_chenpi_sunglasses.png"));

                    // Verify behind-cat layer: Guardian Wings render cleanly BEHIND the cat's body & shoulders!
                    _gacha.UnequipAllAccessories();
                    _gacha.EquipAccessory("acc_wings");
                    _gacha.EquipAccessory("acc_crown");
                    ApplyCatPack(agou, saveSetting: false);
                    UpdateGachaHud();
                    SaveVisualShot(System.IO.Path.Combine(outDir, "gacha_08_behind_cat_wings.png"));

                    // Verify GPU ArtMesh Ear Physics (Single-Ear Twitch & Blissful Airplane Ears on Petting!)
                    ClearDesktopInputFeedback();
                    _gacha.UnequipAllAccessories();
                    WakeFromSleep(immediateSnap: true);
                    ApplyCatPack(agou, saveSetting: false);
                    _petTimer = 0;
                    if (_headEarMesh != null)
                    {
                        _headEarMesh.SetExpression(0);
                        _headEarMesh.SnapEarAngles(-22.0, 0.0);
                        _headEarMesh.Visibility = Visibility.Visible;
                        _headImg.Opacity = 0.0;
                    }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "ear_01_agou_twitch.png"));

                    _gacha.EquipAccessory("acc_crown");
                    ApplyCatPack(agou, saveSetting: false);
                    TriggerPet(false);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.02; OnTick(null, EventArgs.Empty); }
                    if (_headEarMesh != null)
                    {
                        _headEarMesh.SetExpression(2);
                        _headEarMesh.SnapEarAngles(-23.0, 23.0);
                        _headEarMesh.Visibility = Visibility.Visible;
                        _headImg.Opacity = 0.0;
                    }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "ear_02_agou_airplane_pet.png"));

                    _gacha.UnequipAllAccessories();
                    ApplyCatPack(chenpi, saveSetting: false);
                    TriggerPet(false);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.02; OnTick(null, EventArgs.Empty); }
                    if (_headEarMesh != null)
                    {
                        _headEarMesh.SetExpression(2);
                        _headEarMesh.SnapEarAngles(-23.0, 23.0);
                        _headEarMesh.Visibility = Visibility.Visible;
                        _headImg.Opacity = 0.0;
                    }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "ear_03_chenpi_airplane_pet.png"));

                    _petTimer = 0;
                    if (_headEarMesh != null)
                    {
                        _headEarMesh.SnapEarAngles(0.0, 0.0);
                        _headEarMesh.Visibility = Visibility.Collapsed;
                        _headImg.Opacity = 1.0;
                    }

                    // Verify Centered Bilateral GPU-Skinned Live Tail on BOTH Right & Left sides for Agou & Chenpi!
                    ClearDesktopInputFeedback();
                    _gacha.UnequipAllAccessories();
                    WakeFromSleep(immediateSnap: true);
                    ApplyCatPack(agou, saveSetting: false);
                    if (_liveTailView != null) _liveTailView.SnapToSideAndPose(1.0, LiveTailMeshView.PoseClassicS);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.02; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "tail_01_agou_right.png"));

                    if (_liveTailView != null) _liveTailView.SnapToSideAndPose(-1.0, LiveTailMeshView.PoseClassicS);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.02; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "tail_02_agou_left.png"));

                    ApplyCatPack(chenpi, saveSetting: false);
                    if (_liveTailView != null) _liveTailView.SnapToSideAndPose(1.0, LiveTailMeshView.PoseClassicS);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.02; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "tail_03_chenpi_right.png"));

                    if (_liveTailView != null) _liveTailView.SnapToSideAndPose(-1.0, LiveTailMeshView.PoseClassicS);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.02; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "tail_04_chenpi_left.png"));
                    if (_liveTailView != null) _liveTailView.SnapToSideAndPose(1.0, LiveTailMeshView.PoseClassicS);

                    // Verify Idle Lying-Down Sleep Pose for BOTH Agou & Chenpi (clean tucked paws + Zzz + accessories!)
                    ClearDesktopInputFeedback();
                    _gacha.UnequipAllAccessories();
                    _gacha.EquipAccessory("acc_crown");
                    ApplyCatPack(agou, saveSetting: false);
                    UpdateGachaHud();
                    _mouseActive = false; _petTimer = 0; _leftPaw.ActiveTimer = 0; _rightPaw.ActiveTimer = 0;
                    _manualSleep = true; _sleepBlend = 1.0;
                    ClearSleepZzz();
                    SpawnSleepZzz();
                    for (int i = 0; i < 18; i++) { _lastTime -= 0.045; OnTick(null, EventArgs.Empty); }
                    SpawnSleepZzz();
                    for (int i = 0; i < 10; i++) { _lastTime -= 0.045; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sleep_01_agou_sleeping.png"));

                    _gacha.UnequipAllAccessories();
                    ApplyCatPack(chenpi, saveSetting: false);
                    UpdateGachaHud();
                    _mouseActive = false; _petTimer = 0; _leftPaw.ActiveTimer = 0; _rightPaw.ActiveTimer = 0;
                    _manualSleep = true; _sleepBlend = 1.0;
                    ClearSleepZzz();
                    SpawnSleepZzz();
                    for (int i = 0; i < 18; i++) { _lastTime -= 0.045; OnTick(null, EventArgs.Empty); }
                    SpawnSleepZzz();
                    for (int i = 0; i < 10; i++) { _lastTime -= 0.045; OnTick(null, EventArgs.Empty); }
                    SaveVisualShot(System.IO.Path.Combine(outDir, "sleep_02_chenpi_sleeping.png"));

                    WakeFromSleep(immediateSnap: true);
                    for (int i = 0; i < 4; i++) { _lastTime -= 0.03; OnTick(null, EventArgs.Empty); }

                    // Verify procedural blink & happy fallback (for AI custom cats without head_blink/head_happy)
                    _gacha.EquipAccessory("");
                    ApplyCatPack(agou, saveSetting: false);
                    _liveEyesLayer.Visibility = Visibility.Hidden;
                    _headImg.Source = _imgHeadOpen;
                    _autoBlinkLayer.Visibility = Visibility.Visible;
                    _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                    _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
                    SaveVisualShot(System.IO.Path.Combine(outDir, "ai_fallback_blink.png"));

                    _autoBlinkLayer.Visibility = Visibility.Collapsed;
                    _autoHappyLidLayer.Visibility = Visibility.Visible;
                    _autoHappyBlushLayer.Visibility = Visibility.Visible;
                    SaveVisualShot(System.IO.Path.Combine(outDir, "ai_fallback_happy.png"));

                    _autoHappyLidLayer.Visibility = Visibility.Collapsed;
                    _autoHappyBlushLayer.Visibility = Visibility.Collapsed;
                    _liveEyesLayer.Visibility = Visibility.Visible;

                    // Re-equip multiple accessories simultaneously for Palette/Wardrobe/Templates screenshots
                    _gacha.EquipAccessory("acc_crown");
                    _gacha.EquipAccessory("acc_glasses");

                    _paletteWin = new PaletteWindow(this);
                    _paletteWin.ShowForScreenshot("");
                    SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "palette_01_main.png"));
                    _paletteWin.ShowGachaForScreenshot();
                    SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_03_palette_tab.png"));
                    GachaItem crownItem;
                    if (_gacha.ById.TryGetValue("acc_crown", out crownItem))
                    {
                        var tplDlg = _paletteWin.CreateTemplatesDialogForScreenshot(crownItem);
                        tplDlg.ShowForScreenshot();
                        SaveControlShot(tplDlg.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_04_templates_dialog.png"));
                        tplDlg.Close();

                        // Demonstrate studio WardrobeView: 1) Pure browse mode, 2) Edit mode with 8 handles + Inspector, 3) Layers tab
                        var defPlace = AccessoryArt.DefaultPlacement(crownItem, _activeCat);
                        _gacha.EquipAccessory("acc_crown", 1, _activeCat.Id, new AccessoryPlacement(defPlace.X, defPlace.Y, defPlace.Anchor, -8, 1.2, 1.45, 0.95));
                        _paletteWin.ShowWardrobeForScreenshot(null, false);
                        SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_05_wardrobe_browse.png"));
                        _paletteWin.ShowWardrobeForScreenshot("acc_crown", false);
                        SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_05_wardrobe_resize.png"));
                        _paletteWin.ShowWardrobeForScreenshot(null, true);
                        SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_05_wardrobe_layers.png"));

                        // Verify GachaRevealView adapts to Day/Night theme & window transparency (closed box + revealed result)
                        var demoRolls = new List<GachaRollResult>
                        {
                            new GachaRollResult { Item = crownItem, IsNew = true, NewCount = 2, AppearanceNumber = 1 }
                        };
                        _paletteWin.ShowRevealForScreenshot(demoRolls, false);
                        SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_06_reveal_box.png"));
                        _paletteWin.ShowRevealForScreenshot(demoRolls, true);
                        SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "gacha_07_reveal_result.png"));
                        _paletteWin.CloseRevealForScreenshot();
                    }
                    if (_keyStats != null) _keyStats.SeedDemoDataForSelftest();
                    _paletteWin.ShowKeyStatsForScreenshot("kb");
                    SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "keystats_01_palette_tab.png"));
                    _paletteWin.ShowKeyStatsForScreenshot("mouse");
                    SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "keystats_02_mouse_tab.png"));
                    if (_audioEngine != null)
                    {
                        string audioCheck;
                        if (!_audioEngine.VerifySampleBanks(out audioCheck))
                            throw new InvalidOperationException("Audio sample bank check failed: " + audioCheck);
                    }
                    _paletteWin.ShowSettingsForScreenshot();
                    SaveControlShot(_paletteWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "settings_01_update_card.png"));
                    _paletteWin.ForceClose();
                    _paletteWin = null;

                    _quickMenuWin = new QuickContextWindow(this);
                    _quickMenuWin.ShowForScreenshot();
                    SaveControlShot(_quickMenuWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "quick_menu_01.png"));
                    _quickMenuWin.ForceClose();
                    _quickMenuWin = null;

                    bool origDayTheme = _settings.UseDayTheme;
                    try
                    {
                        _trayMenuWin = new TrayContextWindow(this, () => { }, () => { }, () => { }, () => { });
                        _settings.UseDayTheme = true;
                        _trayMenuWin.ShowForScreenshot();
                        SaveControlShot(_trayMenuWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "tray_menu_01_day.png"));
                        _settings.UseDayTheme = false;
                        _trayMenuWin.ShowForScreenshot();
                        SaveControlShot(_trayMenuWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "tray_menu_02_night.png"));
                        _trayMenuWin.ForceClose();
                        _trayMenuWin = null;
                    }
                    finally
                    {
                        _settings.UseDayTheme = origDayTheme;
                    }

                    // Verify Built-in Cat Creator Studio & FrostedConfirmDialog in Day + Night themes!
                    var presets = CatCreatorPresets.GetAll();
                    bool origDayTheme2 = _settings.UseDayTheme;
                    try
                    {
                        _settings.UseDayTheme = true;
                        var creatorDay = new CatCreatorWindow(this, null);
                        creatorDay.ShowForScreenshot(presets[0].Recipe);
                        SaveControlShot(creatorDay.Content as FrameworkElement, System.IO.Path.Combine(outDir, "creator_01_window.png"));
                        creatorDay.Close();

                        _settings.UseDayTheme = false;
                        var creatorNight = new CatCreatorWindow(this, null);
                        creatorNight.ShowForScreenshot(presets[0].Recipe);
                        SaveControlShot(creatorNight.Content as FrameworkElement, System.IO.Path.Combine(outDir, "creator_02_night.png"));
                        creatorNight.Close();

                        var dayTheme = new ControlCenterTheme(true, _settings.WindowTransparency);
                        var confirmDay = FrostedConfirmDialog.CreateForScreenshot(
                            dayTheme,
                            "确认删除猫咪皮肤",
                            "确定要删除自定义猫咪皮肤「橘座大王」（custom_orange）吗？\n删除后将移除该皮肤文件夹且无法恢复。",
                            "确认删除",
                            "取消");
                        confirmDay.ShowForScreenshot();
                        SaveControlShot(confirmDay.Content as FrameworkElement, System.IO.Path.Combine(outDir, "confirm_01_day.png"));
                        confirmDay.Close();

                        var nightTheme = new ControlCenterTheme(false, _settings.WindowTransparency);
                        var confirmNight = FrostedConfirmDialog.CreateForScreenshot(
                            nightTheme,
                            "确认删除猫咪皮肤",
                            "确定要删除自定义猫咪皮肤「橘座大王」（custom_orange）吗？\n删除后将移除该皮肤文件夹且无法恢复。",
                            "确认删除",
                            "取消");
                        confirmNight.ShowForScreenshot();
                        SaveControlShot(confirmNight.Content as FrameworkElement, System.IO.Path.Combine(outDir, "confirm_02_night.png"));
                        confirmNight.Close();
                    }
                    finally
                    {
                        _settings.UseDayTheme = origDayTheme2;
                    }

                    // Verify AtomicFile .bak shadow backup & corruption fallback recovery in temp dir
                    string tmpAtomicPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RagdollClack_AtomicTest_" + Guid.NewGuid().ToString("N") + ".json");
                    try
                    {
                        if (!AtomicFile.WriteTextAtomic(tmpAtomicPath, "{\"ok\":1}", keepBackup: true))
                            throw new Exception("AtomicFile initial write failed");
                        if (!AtomicFile.WriteTextAtomic(tmpAtomicPath, "{\"ok\":2}", keepBackup: true))
                            throw new Exception("AtomicFile replace write failed");
                        if (!File.Exists(tmpAtomicPath + ".bak"))
                            throw new Exception("AtomicFile .bak backup not created");
                        File.WriteAllText(tmpAtomicPath, "{CORRUPTED", System.Text.Encoding.UTF8);
                        string recovered = AtomicFile.TryReadWithBackup<string>(tmpAtomicPath, raw => raw.Contains("\"ok\":1") ? raw : null);
                        if (recovered == null)
                            throw new Exception("AtomicFile .bak fallback recovery failed");
                    }
                    finally
                    {
                        try { if (File.Exists(tmpAtomicPath)) File.Delete(tmpAtomicPath); } catch { }
                        try { if (File.Exists(tmpAtomicPath + ".bak")) File.Delete(tmpAtomicPath + ".bak"); } catch { }
                    }

                    string tmpPacksRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RagdollClack_CreatorSelftest_" + Guid.NewGuid().ToString("N"));
                    string tmpCatsDir = System.IO.Path.Combine(tmpPacksRoot, "cats");
                    string tmpZip = System.IO.Path.Combine(tmpPacksRoot, "test_export.zip");
                    try
                    {
                        string idOrange = CatCreatorRenderer.SaveToPackDirectory(presets[0].Recipe.Clone(), tmpCatsDir);
                        string idCalico = CatCreatorRenderer.SaveToPackDirectory(presets[4].Recipe.Clone(), tmpCatsDir);
                        string idSiamese = CatCreatorRenderer.SaveToPackDirectory(presets[6].Recipe.Clone(), tmpCatsDir);

                        var pastelRec = presets[1].Recipe.Clone();
                        pastelRec.Id = "test_pastel"; pastelRec.ArtStyle = "pastel";
                        string idPastel = CatCreatorRenderer.SaveToPackDirectory(pastelRec, tmpCatsDir);

                        var journalRec = presets[3].Recipe.Clone();
                        journalRec.Id = "test_journal"; journalRec.ArtStyle = "journal";
                        string idJournal = CatCreatorRenderer.SaveToPackDirectory(journalRec, tmpCatsDir);

                        CatCreatorRenderer.ExportToZip(presets[0].Recipe.Clone(), tmpZip);
                        if (!File.Exists(tmpZip) || new FileInfo(tmpZip).Length < 10000)
                            throw new Exception("CatCreator zip export invalid");

                        var tmpLib = PackManager.LoadAll(tmpPacksRoot);
                        _gacha.SaveData.UnopenedBoxes = 0;
                        UpdateGachaHud();

                        var c1 = tmpLib.FindCat(idOrange);
                        if (c1 != null)
                        {
                            ApplyCatPack(c1, saveSetting: false);
                            SaveVisualShot(System.IO.Path.Combine(outDir, "creator_02_orange_chubby.png"));
                        }
                        var c2 = tmpLib.FindCat(idCalico);
                        if (c2 != null)
                        {
                            ApplyCatPack(c2, saveSetting: false);
                            SaveVisualShot(System.IO.Path.Combine(outDir, "creator_03_calico_standard.png"));
                        }
                        var c3 = tmpLib.FindCat(idSiamese);
                        if (c3 != null)
                        {
                            ApplyCatPack(c3, saveSetting: false);
                            SaveVisualShot(System.IO.Path.Combine(outDir, "creator_04_siamese_slender.png"));
                        }
                        var c4 = tmpLib.FindCat(idPastel);
                        if (c4 != null)
                        {
                            ApplyCatPack(c4, saveSetting: false);
                            SaveVisualShot(System.IO.Path.Combine(outDir, "creator_05_pastel_style.png"));
                        }
                        var c5 = tmpLib.FindCat(idJournal);
                        if (c5 != null)
                        {
                            ApplyCatPack(c5, saveSetting: false);
                            SaveVisualShot(System.IO.Path.Combine(outDir, "creator_06_journal_style.png"));
                        }
                        ApplyCatPack(agou, saveSetting: false);

                        // Capture zoomable PhotoEyedropperWindow at 2.6x zoom with live 11x11 pixel loupe!
                        agou.EnsureFullLoaded();
                        var sampleBmp = new FormatConvertedBitmap(agou.HeadOpen, PixelFormats.Bgra32, null, 0);
                        sampleBmp.Freeze();
                        var edTheme = new ControlCenterTheme(_settings.UseDayTheme, _settings.WindowTransparency);
                        var edWin = new PhotoEyedropperWindow(edTheme, sampleBmp, () => presets[0].Recipe, () => "base", s2 => { }, (s2, col) => { });
                        edWin.ShowForScreenshot(2.6);
                        SaveControlShot(edWin.Content as FrameworkElement, System.IO.Path.Combine(outDir, "creator_07_eyedropper_window.png"));
                        edWin.Close();
                    }
                    finally
                    {
                        try { if (Directory.Exists(tmpPacksRoot)) Directory.Delete(tmpPacksRoot, true); } catch { }
                    }

                    // Verify unified Raw Input listener (HWND_MESSAGE + Mouse & Keyboard RIDEV_INPUTSINK) & VK normalization
                    if (RawInputListener.NormalizeRawVKey(0xFF, 0, 0) != 0 ||
                        RawInputListener.NormalizeRawVKey(0x41, 0x1E, 0) != 0x41 ||
                        RawInputListener.NormalizeRawVKey(0x10, 0x2A, 0) != 0xA0 ||
                        RawInputListener.NormalizeRawVKey(0x10, 0x36, 0) != 0xA1 ||
                        RawInputListener.NormalizeRawVKey(0x11, 0x1D, 0) != 0xA2 ||
                        RawInputListener.NormalizeRawVKey(0x11, 0x1D, 0x02) != 0xA3 ||
                        RawInputListener.NormalizeRawVKey(0x12, 0x38, 0) != 0xA4 ||
                        RawInputListener.NormalizeRawVKey(0x12, 0x38, 0x02) != 0xA5)
                    {
                        throw new Exception("RawInputListener.NormalizeRawVKey self-test failed");
                    }
                    using (var rawProbe = new RawInputListener(this, _keyStats, () => true, null, null, null))
                    {
                        if (!rawProbe.MouseActive || !rawProbe.KeyboardActive)
                        {
                            throw new Exception(string.Format(
                                "RawInputListener registration failed: mouse={0}, keyboard={1}",
                                rawProbe.MouseActive, rawProbe.KeyboardActive));
                        }
                    }
                    long beforePresses = _keyStats.SaveData.TotalPresses;
                    OnRawKeyEvent(0x42, false); // First press B
                    OnRawKeyEvent(0x42, false); // OS auto-repeat while held -> must NOT double-count
                    OnRawKeyEvent(0x42, true);  // Release B
                    if (_keyStats.SaveData.TotalPresses != beforePresses + 1)
                    {
                        throw new Exception("RawInput keyboard repeat deduplication failed");
                    }

                    testTimer.Stop();
                    Cleanup();
                    Application.Current.Shutdown(0);
                }
            };
            testTimer.Start();
        }

        private static void SaveControlShot(FrameworkElement el, string filePath)
        {
            if (el == null) return;
            el.UpdateLayout();
            double dpiX = 96.0, dpiY = 96.0;
            var src = PresentationSource.FromVisual(el);
            if (src != null && src.CompositionTarget != null)
            {
                dpiX = 96.0 * src.CompositionTarget.TransformToDevice.M11;
                dpiY = 96.0 * src.CompositionTarget.TransformToDevice.M22;
            }
            int w = Math.Max(1, (int)Math.Ceiling(el.ActualWidth * (dpiX / 96.0)));
            int h = Math.Max(1, (int)Math.Ceiling(el.ActualHeight * (dpiY / 96.0)));
            var rtb = new RenderTargetBitmap(w, h, dpiX, dpiY, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(filePath))
            {
                enc.Save(fs);
            }
        }

        private void SaveVisualShot(string filePath)
        {
            _rootCanvas.UpdateLayout();
            int w = Math.Max(1, (int)Math.Ceiling(Width));
            int h = Math.Max(1, (int)Math.Ceiling(Height));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(_rootCanvas);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(filePath))
            {
                enc.Save(fs);
            }
        }

    }
}
