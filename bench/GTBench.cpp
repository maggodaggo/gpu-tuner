// GPU Tuner Benchmark - kleiner D3D11-GPU-Benchmark
// Rendert eine feste, rechenintensive Szene (Raymarching + anisotrop gefilterte Bodentextur)
// in einer festen Auflösung offscreen und misst die Frametimes.
// Aufruf: GTBench.exe --width 2560 --height 1440 --seconds 30 --warmup 3 --out result.txt

#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <d3d11.h>
#include <dxgi1_5.h>
#include <d3dcommon.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>
#include <math.h>
#include <vector>
#include <algorithm>
#include <string>

typedef HRESULT(WINAPI *PFN_D3DCOMPILE)(LPCVOID, SIZE_T, LPCSTR, const D3D_SHADER_MACRO *, ID3DInclude *,
                                        LPCSTR, LPCSTR, UINT, UINT, ID3DBlob **, ID3DBlob **);

template <class T> static void SafeRelease(T *&p) { if (p) { p->Release(); p = nullptr; } }

static const char *g_hlsl = R"HLSL(
cbuffer CB : register(b0) { float2 res; float time; float pad; };
Texture2D tex : register(t0);
SamplerState samp : register(s0);

struct VSOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

VSOut VSMain(uint id : SV_VertexID)
{
    VSOut o;
    float2 uv = float2((id << 1) & 2, id & 2);
    o.uv = uv;
    o.pos = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
    return o;
}

float sdBox(float3 p, float3 b) { float3 q = abs(p) - b; return length(max(q, 0)) + min(max(q.x, max(q.y, q.z)), 0); }
float sdTorus(float3 p, float2 t) { float2 q = float2(length(p.xz) - t.x, p.y); return length(q) - t.y; }

float objects(float3 p)
{
    float3 c = float3(4.0, 0.0, 4.0);
    float2 cell = floor((p.xz + 2.0) / 4.0);
    float3 q = p;
    q.xz = fmod(abs(p.xz + 2.0), 4.0) - 2.0;
    float h = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
    float bob = 1.0 + 0.4 * sin(time * 1.3 + h * 6.283);
    float d1 = length(q - float3(0, bob, 0)) - 0.75;
    float d2 = sdBox(q - float3(0, 0.35, 0), float3(0.55, 0.35, 0.55)) - 0.05;
    float d3 = sdTorus(q - float3(0, bob, 0), float2(1.1, 0.12));
    float d = min(lerp(d1, d2, step(0.5, h)), d3);
    float dc = length(p.xz) > 30.0 ? 1e5 : d;
    return dc;
}

float map(float3 p) { return min(objects(p), p.y); }

float3 calcNormal(float3 p)
{
    const float2 e = float2(1, -1) * 0.0015;
    return normalize(e.xyy * map(p + e.xyy) + e.yyx * map(p + e.yyx) + e.yxy * map(p + e.yxy) + e.xxx * map(p + e.xxx));
}

float softShadow(float3 ro, float3 rd)
{
    float res = 1.0, t = 0.02;
    [loop] for (int i = 0; i < 48; i++)
    {
        float h = map(ro + rd * t);
        res = min(res, 10.0 * h / t);
        t += clamp(h, 0.02, 0.4);
        if (res < 0.002 || t > 25.0) break;
    }
    return saturate(res);
}

float calcAO(float3 p, float3 n)
{
    float occ = 0.0, sca = 1.0;
    [unroll] for (int i = 0; i < 6; i++)
    {
        float h = 0.02 + 0.13 * i;
        occ += (h - map(p + n * h)) * sca;
        sca *= 0.8;
    }
    return saturate(1.0 - 2.0 * occ);
}

float4 PSScene(VSOut i) : SV_Target
{
    float2 frag = i.uv * res;
    float2 p = (2.0 * frag - res) / res.y;
    p.y = -p.y;

    float a = time * 0.15;
    float3 ro = float3(13.0 * cos(a), 3.2 + 1.2 * sin(time * 0.21), 13.0 * sin(a));
    float3 ta = float3(0, 0.8, 0);
    float3 ww = normalize(ta - ro);
    float3 uu = normalize(cross(ww, float3(0, 1, 0)));
    float3 vv = cross(uu, ww);
    float3 rd = normalize(p.x * uu + p.y * vv + 1.6 * ww);

    // Analytische Bodenkoordinaten fuer Gradienten (in einheitlichem Kontrollfluss)
    float tp = rd.y < -0.0001 ? -ro.y / rd.y : 1000.0;
    float2 guv = (ro.xz + rd.xz * tp) * 0.35;
    float2 gdx = ddx(guv), gdy = ddy(guv);

    float t = 0.0; float hit = 0.0;
    [loop] for (int s = 0; s < 160; s++)
    {
        float d = map(ro + rd * t);
        if (d < 0.0008 * t) { hit = 1.0; break; }
        t += d;
        if (t > 90.0) break;
    }

    float3 sky = lerp(float3(0.55, 0.65, 0.8), float3(0.12, 0.2, 0.45), saturate(rd.y * 2.0));
    float3 col = sky;
    if (hit > 0.5)
    {
        float3 pos = ro + rd * t;
        float3 n = calcNormal(pos);
        float3 albedo;
        if (pos.y < 0.002)
            albedo = tex.SampleGrad(samp, guv, gdx, gdy).rgb;
        else
        {
            float2 cell = floor((pos.xz + 2.0) / 4.0);
            float h = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
            albedo = 0.5 + 0.5 * cos(6.283 * (h + float3(0.0, 0.33, 0.67)));
            albedo *= 0.8;
        }
        float3 lig = normalize(float3(0.6, 0.7, -0.4));
        float dif = saturate(dot(n, lig)) * softShadow(pos + n * 0.01, lig);
        float3 lig2 = normalize(float3(-0.7, 0.4, 0.5));
        float dif2 = saturate(dot(n, lig2)) * softShadow(pos + n * 0.01, lig2);
        float ao = calcAO(pos, n);
        float3 hal = normalize(lig - rd);
        float spe = pow(saturate(dot(n, hal)), 48.0) * dif;
        col = albedo * (1.6 * dif * float3(1.0, 0.92, 0.8) + 0.6 * dif2 * float3(0.5, 0.6, 1.0) + 0.35 * ao * sky) + spe;
        col = lerp(col, sky, 1.0 - exp(-0.0009 * t * t));
    }
    col = col / (1.0 + col);
    col = pow(col, 1.0 / 2.2);
    return float4(col, 1);
}

float4 PSBlit(VSOut i) : SV_Target { return tex.Sample(samp, i.uv); }
)HLSL";

struct CB { float resX, resY, time, pad; };

static int g_width = 1920, g_height = 1080;
static double g_seconds = 30, g_warmup = 3;
static std::wstring g_out;
static bool g_abort = false;
static HWND g_hwnd = nullptr;

static LRESULT CALLBACK WndProc(HWND h, UINT m, WPARAM w, LPARAM l)
{
    switch (m)
    {
    case WM_KEYDOWN: if (w == VK_ESCAPE) { g_abort = true; } return 0;
    case WM_CLOSE: g_abort = true; return 0;
    case WM_DESTROY: PostQuitMessage(0); return 0;
    }
    return DefWindowProcW(h, m, w, l);
}

static void WriteResult(const std::wstring &text)
{
    if (g_out.empty()) return;
    FILE *f = _wfopen(g_out.c_str(), L"wb");
    if (!f) return;
    // UTF-8 schreiben
    int n = WideCharToMultiByte(CP_UTF8, 0, text.c_str(), (int)text.size(), nullptr, 0, nullptr, nullptr);
    std::string s(n, '\0');
    WideCharToMultiByte(CP_UTF8, 0, text.c_str(), (int)text.size(), &s[0], n, nullptr, nullptr);
    fwrite(s.data(), 1, s.size(), f);
    fclose(f);
}

static int Fail(const wchar_t *msg, HRESULT hr)
{
    wchar_t buf[512];
    swprintf(buf, 512, L"status=error\r\nmessage=%ls (0x%08X)\r\n", msg, (unsigned)hr);
    WriteResult(buf);
    if (g_out.empty()) MessageBoxW(nullptr, buf, L"GPU Tuner Benchmark", MB_ICONERROR);
    return 1;
}

static void ParseArgs()
{
    int argc = 0;
    LPWSTR *argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    for (int i = 1; i < argc; i++)
    {
        std::wstring a = argv[i];
        auto next = [&](void) -> const wchar_t * { return (i + 1 < argc) ? argv[++i] : L""; };
        if (a == L"--width") g_width = _wtoi(next());
        else if (a == L"--height") g_height = _wtoi(next());
        else if (a == L"--seconds") g_seconds = _wtof(next());
        else if (a == L"--warmup") g_warmup = _wtof(next());
        else if (a == L"--out") g_out = next();
    }
    LocalFree(argv);
    g_width = std::max(320, std::min(g_width, 7680));
    g_height = std::max(240, std::min(g_height, 4320));
    g_seconds = std::max(5.0, std::min(g_seconds, 600.0));
    g_warmup = std::max(0.0, std::min(g_warmup, 30.0));
}

static double Percentile(std::vector<double> v, double p) // p in [0,1]
{
    if (v.empty()) return 0;
    std::sort(v.begin(), v.end());
    double idx = p * (v.size() - 1);
    size_t lo = (size_t)floor(idx), hi = (size_t)ceil(idx);
    double f = idx - lo;
    return v[lo] * (1 - f) + v[hi] * f;
}

int WINAPI wWinMain(HINSTANCE hInst, HINSTANCE, LPWSTR, int)
{
    ParseArgs();
    SetProcessDPIAware();

    // Fenster: max. 1280x720 Client, Seitenverhaeltnis der Renderaufloesung
    int cw = 1280, ch = (int)(1280.0 * g_height / g_width);
    if (ch > 720) { ch = 720; cw = (int)(720.0 * g_width / g_height); }

    WNDCLASSEXW wc = {sizeof(wc)};
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hInst;
    wc.hCursor = LoadCursor(nullptr, IDC_ARROW);
    wc.lpszClassName = L"GTBenchWnd";
    wc.hIcon = LoadIcon(nullptr, IDI_APPLICATION);
    RegisterClassExW(&wc);
    RECT r = {0, 0, cw, ch};
    DWORD style = WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX;
    AdjustWindowRect(&r, style, FALSE);
    g_hwnd = CreateWindowExW(0, wc.lpszClassName, L"GPU Tuner Benchmark", style, CW_USEDEFAULT, CW_USEDEFAULT,
                             r.right - r.left, r.bottom - r.top, nullptr, nullptr, hInst, nullptr);
    if (!g_hwnd) return Fail(L"Fenster konnte nicht erstellt werden", HRESULT_FROM_WIN32(GetLastError()));
    ShowWindow(g_hwnd, SW_SHOW);
    SetForegroundWindow(g_hwnd);

    // Adapter: NVIDIA bevorzugen
    IDXGIFactory1 *factory = nullptr;
    HRESULT hr = CreateDXGIFactory1(__uuidof(IDXGIFactory1), (void **)&factory);
    if (FAILED(hr)) return Fail(L"DXGI-Factory fehlgeschlagen", hr);
    IDXGIAdapter1 *adapter = nullptr, *chosen = nullptr;
    std::wstring gpuName = L"unbekannt";
    for (UINT i = 0; factory->EnumAdapters1(i, &adapter) != DXGI_ERROR_NOT_FOUND; i++)
    {
        DXGI_ADAPTER_DESC1 d;
        adapter->GetDesc1(&d);
        if (!(d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) && (d.VendorId == 0x10DE || !chosen))
        {
            if (chosen) chosen->Release();
            chosen = adapter;
            gpuName = d.Description;
            if (d.VendorId == 0x10DE) break;
        }
        else
            adapter->Release();
    }

    bool tearing = false;
    {
        IDXGIFactory5 *f5 = nullptr;
        if (SUCCEEDED(factory->QueryInterface(__uuidof(IDXGIFactory5), (void **)&f5)))
        {
            BOOL allow = FALSE;
            if (SUCCEEDED(f5->CheckFeatureSupport(DXGI_FEATURE_PRESENT_ALLOW_TEARING, &allow, sizeof(allow))))
                tearing = allow != FALSE;
            f5->Release();
        }
    }

    ID3D11Device *dev = nullptr;
    ID3D11DeviceContext *ctx = nullptr;
    D3D_FEATURE_LEVEL fls[] = {D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0};
    D3D_FEATURE_LEVEL got;
    hr = D3D11CreateDevice(chosen, chosen ? D3D_DRIVER_TYPE_UNKNOWN : D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, fls, 2,
                           D3D11_SDK_VERSION, &dev, &got, &ctx);
    if (FAILED(hr))
        hr = D3D11CreateDevice(chosen, chosen ? D3D_DRIVER_TYPE_UNKNOWN : D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, fls + 1, 1,
                               D3D11_SDK_VERSION, &dev, &got, &ctx);
    if (FAILED(hr)) return Fail(L"D3D11-Geraet konnte nicht erstellt werden", hr);

    // Swapchain (Flip-Modell)
    DXGI_SWAP_CHAIN_DESC sd = {};
    sd.BufferDesc.Width = cw;
    sd.BufferDesc.Height = ch;
    sd.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    sd.SampleDesc.Count = 1;
    sd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    sd.BufferCount = 2;
    sd.OutputWindow = g_hwnd;
    sd.Windowed = TRUE;
    sd.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD;
    sd.Flags = tearing ? DXGI_SWAP_CHAIN_FLAG_ALLOW_TEARING : 0;
    IDXGISwapChain *swap = nullptr;
    hr = factory->CreateSwapChain(dev, &sd, &swap);
    if (FAILED(hr))
    {
        // Fallback fuer aeltere Systeme
        tearing = false;
        sd.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;
        sd.BufferCount = 1;
        sd.Flags = 0;
        hr = factory->CreateSwapChain(dev, &sd, &swap);
    }
    if (FAILED(hr)) return Fail(L"Swapchain fehlgeschlagen", hr);
    factory->MakeWindowAssociation(g_hwnd, DXGI_MWA_NO_ALT_ENTER);

    ID3D11Texture2D *bb = nullptr;
    swap->GetBuffer(0, __uuidof(ID3D11Texture2D), (void **)&bb);
    ID3D11RenderTargetView *bbRTV = nullptr;
    dev->CreateRenderTargetView(bb, nullptr, &bbRTV);
    SafeRelease(bb);

    // Offscreen-Ziel in Benchmark-Aufloesung
    D3D11_TEXTURE2D_DESC td = {};
    td.Width = g_width;
    td.Height = g_height;
    td.MipLevels = 1;
    td.ArraySize = 1;
    td.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    td.SampleDesc.Count = 1;
    td.Usage = D3D11_USAGE_DEFAULT;
    td.BindFlags = D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE;
    ID3D11Texture2D *off = nullptr;
    hr = dev->CreateTexture2D(&td, nullptr, &off);
    if (FAILED(hr)) return Fail(L"Offscreen-Textur fehlgeschlagen", hr);
    ID3D11RenderTargetView *offRTV = nullptr;
    ID3D11ShaderResourceView *offSRV = nullptr;
    dev->CreateRenderTargetView(off, nullptr, &offRTV);
    dev->CreateShaderResourceView(off, nullptr, &offSRV);

    // Bodentextur mit Mipmaps (prozedural)
    const int TS = 1024;
    std::vector<unsigned> pix(TS * TS);
    for (int y = 0; y < TS; y++)
        for (int x = 0; x < TS; x++)
        {
            bool chk = ((x / 64) + (y / 64)) & 1;
            bool line = (x % 64) < 2 || (y % 64) < 2;
            unsigned n = (unsigned)((x * 73856093u) ^ (y * 19349663u)) % 40;
            int c = line ? 230 : (chk ? 170 : 60) + (int)n;
            int rC = c, gC = (int)(c * 0.95), bC = (int)(c * 0.85);
            if (line) { rC = 118; gC = 185; bC = 0; }
            pix[y * TS + x] = 0xFF000000u | (bC << 16) | (gC << 8) | rC;
        }
    D3D11_TEXTURE2D_DESC gtd = {};
    gtd.Width = TS;
    gtd.Height = TS;
    gtd.MipLevels = 0;
    gtd.ArraySize = 1;
    gtd.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    gtd.SampleDesc.Count = 1;
    gtd.Usage = D3D11_USAGE_DEFAULT;
    gtd.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
    gtd.MiscFlags = D3D11_RESOURCE_MISC_GENERATE_MIPS;
    ID3D11Texture2D *gtex = nullptr;
    hr = dev->CreateTexture2D(&gtd, nullptr, &gtex);
    if (FAILED(hr)) return Fail(L"Bodentextur fehlgeschlagen", hr);
    ctx->UpdateSubresource(gtex, 0, nullptr, pix.data(), TS * 4, 0);
    ID3D11ShaderResourceView *gSRV = nullptr;
    dev->CreateShaderResourceView(gtex, nullptr, &gSRV);
    ctx->GenerateMips(gSRV);

    // Shader zur Laufzeit kompilieren
    HMODULE dc = LoadLibraryW(L"d3dcompiler_47.dll");
    if (!dc) return Fail(L"d3dcompiler_47.dll nicht gefunden", HRESULT_FROM_WIN32(GetLastError()));
    PFN_D3DCOMPILE pCompile = (PFN_D3DCOMPILE)(void *)GetProcAddress(dc, "D3DCompile");
    if (!pCompile) return Fail(L"D3DCompile nicht gefunden", E_FAIL);
    auto compile = [&](const char *entry, const char *target, ID3DBlob **out) -> HRESULT {
        ID3DBlob *err = nullptr;
        HRESULT h = pCompile(g_hlsl, strlen(g_hlsl), "gtbench.hlsl", nullptr, nullptr, entry, target,
                             (1 << 15) /*OPTIMIZATION_LEVEL3*/, 0, out, &err);
        if (FAILED(h) && err)
        {
            std::string e((const char *)err->GetBufferPointer(), err->GetBufferSize());
            std::wstring we(e.begin(), e.end());
            WriteResult(L"status=error\r\nmessage=Shader: " + we + L"\r\n");
        }
        SafeRelease(err);
        return h;
    };
    ID3DBlob *bVS = nullptr, *bPS = nullptr, *bBlit = nullptr;
    if (FAILED(hr = compile("VSMain", "vs_5_0", &bVS)) || FAILED(hr = compile("PSScene", "ps_5_0", &bPS)) ||
        FAILED(hr = compile("PSBlit", "ps_5_0", &bBlit)))
    {
        if (g_out.empty()) MessageBoxW(nullptr, L"Shader-Kompilierung fehlgeschlagen", L"GTBench", MB_ICONERROR);
        return 1;
    }
    ID3D11VertexShader *vs = nullptr;
    ID3D11PixelShader *psScene = nullptr, *psBlit = nullptr;
    dev->CreateVertexShader(bVS->GetBufferPointer(), bVS->GetBufferSize(), nullptr, &vs);
    dev->CreatePixelShader(bPS->GetBufferPointer(), bPS->GetBufferSize(), nullptr, &psScene);
    dev->CreatePixelShader(bBlit->GetBufferPointer(), bBlit->GetBufferSize(), nullptr, &psBlit);
    SafeRelease(bVS); SafeRelease(bPS); SafeRelease(bBlit);
    if (!vs || !psScene || !psBlit) return Fail(L"Shader-Erstellung fehlgeschlagen", E_FAIL);

    D3D11_BUFFER_DESC cbd = {};
    cbd.ByteWidth = sizeof(CB);
    cbd.Usage = D3D11_USAGE_DEFAULT;
    cbd.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    ID3D11Buffer *cb = nullptr;
    dev->CreateBuffer(&cbd, nullptr, &cb);

    D3D11_SAMPLER_DESC sdesc = {};
    sdesc.Filter = D3D11_FILTER_ANISOTROPIC;
    sdesc.AddressU = sdesc.AddressV = sdesc.AddressW = D3D11_TEXTURE_ADDRESS_WRAP;
    sdesc.MaxAnisotropy = 16;
    sdesc.MaxLOD = D3D11_FLOAT32_MAX;
    sdesc.ComparisonFunc = D3D11_COMPARISON_NEVER;
    ID3D11SamplerState *sAniso = nullptr, *sLin = nullptr;
    dev->CreateSamplerState(&sdesc, &sAniso);
    sdesc.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR;
    sdesc.AddressU = sdesc.AddressV = sdesc.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
    sdesc.MaxAnisotropy = 1;
    dev->CreateSamplerState(&sdesc, &sLin);

    ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    ctx->IASetInputLayout(nullptr);
    ctx->VSSetShader(vs, nullptr, 0);

    LARGE_INTEGER freq, t0, tPrev, tNow;
    QueryPerformanceFrequency(&freq);
    QueryPerformanceCounter(&t0);
    tPrev = t0;
    std::vector<double> ft; // Frametimes in ms (Messphase)
    ft.reserve(200000);
    double lastTitle = 0;
    int titleFrames = 0;
    bool measuring = false;
    double measureStart = 0;
    MSG msg;
    bool running = true;

    while (running)
    {
        while (PeekMessageW(&msg, nullptr, 0, 0, PM_REMOVE))
        {
            if (msg.message == WM_QUIT) running = false;
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        if (g_abort || !running) break;

        QueryPerformanceCounter(&tNow);
        double el = (double)(tNow.QuadPart - t0.QuadPart) / freq.QuadPart;

        // Szene (Zeit fest an die Uhr gebunden -> gleicher Kameraweg in jedem Lauf)
        CB c = {(float)g_width, (float)g_height, (float)el, 0};
        ctx->UpdateSubresource(cb, 0, nullptr, &c, 0, 0);
        D3D11_VIEWPORT vp = {0, 0, (float)g_width, (float)g_height, 0, 1};
        ctx->RSSetViewports(1, &vp);
        ctx->OMSetRenderTargets(1, &offRTV, nullptr);
        ctx->PSSetShader(psScene, nullptr, 0);
        ctx->PSSetConstantBuffers(0, 1, &cb);
        ctx->PSSetShaderResources(0, 1, &gSRV);
        ctx->PSSetSamplers(0, 1, &sAniso);
        ctx->Draw(3, 0);

        // Ausgabe ins Fenster
        ID3D11ShaderResourceView *nullSRV = nullptr;
        D3D11_VIEWPORT vp2 = {0, 0, (float)cw, (float)ch, 0, 1};
        ctx->RSSetViewports(1, &vp2);
        ctx->OMSetRenderTargets(1, &bbRTV, nullptr);
        ctx->PSSetShader(psBlit, nullptr, 0);
        ctx->PSSetShaderResources(0, 1, &offSRV);
        ctx->PSSetSamplers(0, 1, &sLin);
        ctx->Draw(3, 0);
        ctx->PSSetShaderResources(0, 1, &nullSRV);

        hr = swap->Present(0, tearing ? DXGI_PRESENT_ALLOW_TEARING : 0);
        if (FAILED(hr)) return Fail(L"Present fehlgeschlagen (Geraet verloren?)", hr);

        QueryPerformanceCounter(&tNow);
        double frameMs = (double)(tNow.QuadPart - tPrev.QuadPart) * 1000.0 / freq.QuadPart;
        tPrev = tNow;
        el = (double)(tNow.QuadPart - t0.QuadPart) / freq.QuadPart;

        if (!measuring && el >= g_warmup) { measuring = true; measureStart = el; }
        else if (measuring) ft.push_back(frameMs);

        titleFrames++;
        if (el - lastTitle >= 0.5)
        {
            wchar_t title[256];
            double fps = titleFrames / (el - lastTitle);
            if (measuring)
                swprintf(title, 256, L"GPU Tuner Benchmark  |  %dx%d  |  %.0f FPS  |  noch %.0f s  |  Esc = Abbruch",
                         g_width, g_height, fps, std::max(0.0, g_seconds - (el - measureStart)));
            else
                swprintf(title, 256, L"GPU Tuner Benchmark  |  Aufwaermen ...  |  %.0f FPS", fps);
            SetWindowTextW(g_hwnd, title);
            lastTitle = el;
            titleFrames = 0;
        }
        if (measuring && el - measureStart >= g_seconds) break;
    }

    std::wstring res;
    wchar_t line[512];
    if (g_abort || ft.size() < 10)
    {
        res = L"status=aborted\r\n";
    }
    else
    {
        double total = 0, mn = 1e9, mx = 0;
        for (double v : ft) { total += v; mn = std::min(mn, v); mx = std::max(mx, v); }
        double avgFps = ft.size() * 1000.0 / total;
        double p99 = Percentile(ft, 0.99), p999 = Percentile(ft, 0.999), p50 = Percentile(ft, 0.5);
        res = L"status=ok\r\n";
        swprintf(line, 512, L"avg_fps=%.2f\r\nlow1_fps=%.2f\r\nlow01_fps=%.2f\r\nmedian_ms=%.3f\r\nmin_ms=%.3f\r\nmax_ms=%.3f\r\nframes=%u\r\nseconds=%.2f\r\n",
                 avgFps, 1000.0 / p99, 1000.0 / p999, p50, mn, mx, (unsigned)ft.size(), total / 1000.0);
        res += line;
    }
    swprintf(line, 512, L"width=%d\r\nheight=%d\r\ntearing=%d\r\n", g_width, g_height, tearing ? 1 : 0);
    res += line;
    res += L"gpu=" + gpuName + L"\r\n";
    WriteResult(res);

    ctx->ClearState();
    SafeRelease(cb); SafeRelease(sAniso); SafeRelease(sLin); SafeRelease(vs); SafeRelease(psScene); SafeRelease(psBlit);
    SafeRelease(gSRV); SafeRelease(gtex); SafeRelease(offSRV); SafeRelease(offRTV); SafeRelease(off); SafeRelease(bbRTV);
    SafeRelease(swap); SafeRelease(ctx); SafeRelease(dev); SafeRelease(chosen); SafeRelease(factory);
    DestroyWindow(g_hwnd);
    return 0;
}
