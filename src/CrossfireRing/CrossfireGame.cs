using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using CrossfireRing.Core;
using CrossfireRing.Core.Game;
using CrossfireRing.Core.Game.Rendering;
using CrossfireRing.Core.Rendering;
using CoreInput = CrossfireRing.Core.Input;

namespace CrossfireRing;

/// <summary>
/// MonoGame host. Its job is narrow: translate devices into the engine's <see cref="CoreInput.InputState"/>,
/// run the fixed-step simulation, then hand the frame to the backend renderer.
/// </summary>
public sealed class CrossfireGame : Game
{
    private const int ViewWidth = 640;
    private const int ViewHeight = 360;
    private const float FixedStep = 1f / 60f;

    private readonly GraphicsDeviceManager _graphics;
    private MonoGameRenderer _renderer = null!;
    private readonly WorldRenderer _worldRenderer = new();
    private readonly HudRenderer _hudRenderer;

    private readonly GameSimulation _simulation;

    private RenderTarget2D _surface = null!;
    private SpriteBatch _batch = null!;
    private float _accumulator;
    private KeyboardState _previousKeys;
    private MouseState _previousMouse;
    private uint _pressedActions;

    public CrossfireGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = ViewWidth * 2,
            PreferredBackBufferHeight = ViewHeight * 2,
            SynchronizeWithVerticalRetrace = true,
            HardwareModeSwitch = false
        };

        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        IsFixedTimeStep = false;
        Window.Title = "CROSSFIRE RING";

        _hudRenderer = new HudRenderer(_worldRenderer);
        _simulation = new GameSimulation(LevelFactory.Create());
        _simulation.Populate();
    }

    protected override void LoadContent()
    {
        _surface = new RenderTarget2D(GraphicsDevice, ViewWidth, ViewHeight, false, SurfaceFormat.Color, DepthFormat.None);
        _batch = new SpriteBatch(GraphicsDevice);
        _renderer = new MonoGameRenderer(GraphicsDevice, _batch, _surface, new PixelSprites(GraphicsDevice), ViewWidth, ViewHeight);
    }

    protected override void Update(GameTime gameTime)
    {
        float deltaTime = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f);
        _accumulator += deltaTime;

        var keys = Keyboard.GetState();
        var mouse = Mouse.GetState();

        _simulation.SetLocalInput(BuildInput(keys, mouse));
        _pressedActions = 0u;

        if (_simulation.LocalSniping)
        {
            var farCamera = _simulation.ScopeCamera(ViewWidth, ViewHeight);
            _simulation.SetLocalAim(farCamera.ScreenToWorld(PointerInVirtualSpace(mouse)));
        }

        while (_accumulator >= FixedStep)
        {
            _simulation.Tick(FixedStep);
            _accumulator -= FixedStep;
        }

        if (IsNewKey(keys, Keys.Escape)) Exit();

        _previousKeys = keys;
        _previousMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.SetRenderTarget(_surface);
        GraphicsDevice.Clear(Color.Black);

        _renderer.Begin();
        var camera = _simulation.WorldCamera(ViewWidth, ViewHeight);
        bool sniping = _simulation.LocalSniping;
        var pointer = PointerInVirtualSpace(Mouse.GetState());

        if (sniping)
        {
            _hudRenderer.Draw(_renderer, _simulation, pointer, true);
        }
        else
        {
            _worldRenderer.Draw(_renderer, _simulation, camera);
            _hudRenderer.Draw(_renderer, _simulation, pointer, false);
        }

        _renderer.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);

        // Point sampling is what keeps the 640x360 art crisp at any window size.
        _batch.Begin(samplerState: SamplerState.PointClamp);
        _batch.Draw(_surface, new Rectangle(0, 0, GraphicsDevice.PresentationParameters.BackBufferWidth,
            GraphicsDevice.PresentationParameters.BackBufferHeight), Color.White);
        _batch.End();

        base.Draw(gameTime);
    }

    private CoreInput.InputState BuildInput(KeyboardState keys, MouseState mouse)
    {
        uint held = 0u;
        if (keys.IsKeyDown(Keys.A) || keys.IsKeyDown(Keys.Left)) held |= (uint)CoreInput.GameAction.MoveLeft;
        if (keys.IsKeyDown(Keys.D) || keys.IsKeyDown(Keys.Right)) held |= (uint)CoreInput.GameAction.MoveRight;
        if (keys.IsKeyDown(Keys.W) || keys.IsKeyDown(Keys.Up)) held |= (uint)CoreInput.GameAction.ClimbUp;
        if (keys.IsKeyDown(Keys.S) || keys.IsKeyDown(Keys.Down)) held |= (uint)CoreInput.GameAction.ClimbDown;
        if (mouse.LeftButton == ButtonState.Pressed) held |= (uint)CoreInput.GameAction.Fire;
        if (keys.IsKeyDown(Keys.Q)) held |= (uint)CoreInput.GameAction.DropFlag;

        if (IsNewKey(keys, Keys.Space)) _pressedActions |= (uint)CoreInput.GameAction.Jump;
        if (IsNewKey(keys, Keys.E)) _pressedActions |= (uint)CoreInput.GameAction.EnterSniper;
        if (IsNewMouseClick(mouse)) _pressedActions |= (uint)CoreInput.GameAction.Fire;

        return new CoreInput.InputState(held, _pressedActions);
    }

    private Vec2 PointerInVirtualSpace(MouseState mouse)
    {
        var bounds = GraphicsDevice.PresentationParameters;
        float scaleX = ViewWidth / (float)Math.Max(1, bounds.BackBufferWidth);
        float scaleY = ViewHeight / (float)Math.Max(1, bounds.BackBufferHeight);
        return new Vec2(mouse.X * scaleX, mouse.Y * scaleY);
    }

    private bool IsNewKey(KeyboardState keys, Keys key) =>
        keys.IsKeyDown(key) && _previousKeys.IsKeyUp(key);

    private bool IsNewMouseClick(MouseState mouse) =>
        mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
}
