using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using versaoCsharp.Models;
using versaoCsharp.Services;

namespace versaoCsharp.Controllers
{
    [Authorize]
    public class AuthController : Controller
    {
        private readonly AuthService _authService;
        private readonly ILogger<AuthController> _logger;
        private readonly SgqAccessService? _sgq;

        public AuthController(AuthService authService, ILogger<AuthController> logger, SgqAccessService? sgq = null)
        {
            _authService = authService;
            _logger = logger;
            _sgq = sgq;
        }

        [HttpGet("/login")]
        [AllowAnonymous]
        public IActionResult Login()
        {
            ViewData["SgqEnabled"] = _sgq?.Enabled == true;
            return View();
        }

        [HttpPost("/login")]
        [AllowAnonymous]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> LoginPost()
        {
            var email = Request.Form["email"].ToString();
            var senha = Request.Form["password"].ToString();
            var rememberFlag = Request.Form["remember"].ToString();
            var remember = !string.IsNullOrEmpty(rememberFlag) &&
                           (rememberFlag == "true" || rememberFlag == "on" || rememberFlag == "1");

            var usuario = await _authService.AutenticarAsync(email, senha);
            if (usuario == null)
            {
                Response.StatusCode = 401;
                return Json(new { success = false, message = "E-mail ou senha inválidos" });
            }

            var principal = UsuarioPrincipalFactory.Criar(usuario);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = remember
                });

            var nextPage = "/DASHBOARD-CONF";
            var accept = Request.Headers["Accept"].ToString() ?? string.Empty;
            if (accept.Contains("application/json"))
            {
                return Json(new { success = true, redirect = nextPage });
            }

            return Redirect(nextPage);
        }

        [HttpGet("/logout")]
        public IActionResult LogoutGet()
        {
            return StatusCode(405);
        }

        [HttpPost("/logout")]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            var accept = Request.Headers["Accept"].ToString() ?? string.Empty;
            if (accept.Contains("application/json"))
            {
                return Json(new { success = true, redirect = "/login" });
            }

            return Redirect("/login");
        }

        [HttpGet("/novo-usuario")]
        [Authorize(Roles = PerfisAcesso.UserAdm)]
        public IActionResult NovoUsuario()
        {
            ViewData["SgqConfigured"] = _sgq?.Configured == true;
            return View("novo_usuario");
        }

        [HttpGet("/acessos-sgq")]
        [Authorize(Roles = PerfisAcesso.UserAdm)]
        public IActionResult AcessosSgq() => _sgq?.Configured == true ? View("acessos_sgq") : NotFound();

        [HttpGet("/meu-perfil")]
        public IActionResult MeuPerfil()
        {
            ViewData["ActiveNav"] = "perfil";
            if (UsuarioPrincipalFactory.UsaSgq(User))
            {
                ViewData["SgqUrl"] = _sgq?.Options.BaseUrl.TrimEnd('/') ?? "";
                return View("meu_perfil_sgq");
            }
            return View("meu_perfil");
        }

        [HttpPost("/novo-usuario")]
        [Authorize(Roles = PerfisAcesso.UserAdm)]
        public async Task<IActionResult> NovoUsuarioPost([FromBody] CriarUsuarioRequest dados)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    Response.StatusCode = 400;
                    return Json(new { success = false, message = "Os dados do usuário são inválidos." });
                }

                var senha = dados.Senha ?? string.Empty;
                if (string.IsNullOrWhiteSpace(senha))
                {
                    senha = _authService.GerarSenhaTemporaria();
                }

                var usuario = await _authService.CriarUsuarioAsync(
                    dados.Name,
                    dados.Login,
                    dados.Email,
                    senha,
                    dados.Perfil,
                    dados.Empresa
                );

                return Json(new { success = true, message = "Usuário criado com sucesso", usuario_id = usuario.Id, senha_temporaria = senha });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Falha de validação ao criar usuário");
                Response.StatusCode = 400;
                return Json(new { success = false, message = ex.Message });
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Erro ao criar usuário");
                Response.StatusCode = 400;
                return Json(new { success = false, message = "Erro ao criar usuário" });
            }
        }

        [HttpGet("/api/usuarios")]
        public async Task<IActionResult> ListarUsuarios()
        {
            Response.Headers.CacheControl = "no-store, no-cache";
            var currentUserId = GetCurrentUserId();
            if (!currentUserId.HasValue)
            {
                Response.StatusCode = 401;
                return Json(new { success = false, message = "Não autenticado" });
            }

            try
            {
                if (User.IsInRole(PerfisAcesso.UserAdm))
                {
                    var usuarios = await _authService.ListarUsuariosAsync();
                    return Json(new
                    {
                        success = true,
                        usuarios = usuarios.Select(usuario => new
                        {
                            id = usuario.Id,
                            name = usuario.Name,
                            login = usuario.Login,
                            email = usuario.Email,
                            perfil = PerfilVisivel(usuario),
                            empresa = usuario.Empresa,
                            ativo = usuario.Ativo,
                            sgq_user_id = usuario.SgqUserId,
                            possui_senha_local = AuthService.TemSenhaLocal(usuario),
                            is_admin = usuario.Perfil == PerfisAcesso.UserAdm
                        })
                    });
                }

                var usuario = await _authService.BuscarPorIdAsync(currentUserId.Value);
                return Json(new
                {
                    success = true,
                    usuarios = new[]
                    {
                        new
                        {
                            id = usuario.Id,
                            name = usuario.Name,
                            login = usuario.Login,
                            email = usuario.Email,
                            perfil = PerfilVisivel(usuario),
                            empresa = usuario.Empresa,
                            ativo = usuario.Ativo
                        }
                    }
                });
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Erro ao listar usuários");
                Response.StatusCode = 500;
                return Json(new { success = false, message = "Não foi possível carregar os usuários." });
            }
        }

        [HttpGet("/api/usuarios/{id:int}")]
        public async Task<IActionResult> ObterUsuario(int id)
        {
            if (!CanManageUser(id))
            {
                Response.StatusCode = 403;
                return Json(new { success = false, message = "Acesso negado" });
            }

            try
            {
                var u = await _authService.BuscarPorIdAsync(id);
                return Json(new
                {
                    success = true,
                    usuario = new { id = u.Id, name = u.Name, login = u.Login, email = u.Email, perfil = PerfilVisivel(u), empresa = u.Empresa, ativo = u.Ativo }
                });
            }
            catch (System.Exception ex)
            {
                _logger.LogWarning(ex, "Usuário não encontrado ou indisponível: {UsuarioId}", id);
                Response.StatusCode = 404;
                return Json(new { success = false, message = "Usuário não encontrado." });
            }
        }

        [HttpPut("/api/usuarios/{id:int}")]
        public async Task<IActionResult> AtualizarUsuario(int id, [FromBody] AtualizarUsuarioRequest dados)
        {
            if (!CanManageUser(id))
            {
                Response.StatusCode = 403;
                return Json(new { success = false, message = "Acesso negado" });
            }

            try
            {
                if (UsuarioPrincipalFactory.UsaSgq(User) && !string.IsNullOrWhiteSpace(dados.Senha))
                    return BadRequest(new { message = "A senha local só pode ser alterada após entrar com as credenciais do Controle Interno. Sua senha SGQ é gerenciada no SGQ." });
                if (!ModelState.IsValid)
                {
                    Response.StatusCode = 400;
                    return Json(new { success = false, message = "Os dados do usuário são inválidos." });
                }

                var dadosAtualizacao = new Dictionary<string, string?>
                {
                    ["name"] = dados.Name,
                    ["login"] = dados.Login,
                    ["email"] = dados.Email,
                    ["perfil"] = dados.Perfil,
                    ["empresa"] = dados.Empresa,
                    ["ativo"] = dados.Ativo,
                    ["senha"] = dados.Senha
                };

                if (_sgq?.Enabled == true && IsCurrentUser(id) && User.IsInRole(PerfisAcesso.UserAdm)
                    && (dados.Ativo is "false" or "0" || !string.IsNullOrWhiteSpace(dados.Perfil) && dados.Perfil != PerfisAcesso.UserAdm))
                    return BadRequest(new { message = "Preserve seu próprio acesso de administrador." });

                if (!User.IsInRole(PerfisAcesso.UserAdm))
                {
                    dadosAtualizacao = new Dictionary<string, string?> { ["senha"] = dados.Senha };
                }

                var u = await _authService.AtualizarUsuarioAsync(id, dadosAtualizacao);

                if (IsCurrentUser(id) && !u.Ativo)
                {
                    await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
                else if (IsCurrentUser(id))
                {
                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        UsuarioPrincipalFactory.Criar(u, User.FindFirstValue(UsuarioPrincipalFactory.SgqStampClaim)),
                        await PropriedadesSessaoAtual());
                }

                return Json(new
                {
                    success = true,
                    message = "Usuário atualizado com sucesso",
                    usuario = new { id = u.Id, name = u.Name, login = u.Login, email = u.Email, perfil = PerfilVisivel(u), empresa = u.Empresa, ativo = u.Ativo }
                });
            }
            catch (System.Exception ex)
            {
                Response.StatusCode = 400;
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("/api/usuarios/diretorio-sgq")]
        [Authorize(Roles = PerfisAcesso.UserAdm)]
        public async Task<IActionResult> DiretorioSgq(CancellationToken ct)
        {
            Response.Headers.CacheControl = "no-store";
            if (_sgq?.Configured != true) return StatusCode(503, new { message = "Integração SGQ não configurada." });
            try { return Json(new { success = true, pessoas = await _sgq.DirectoryAsync(ct) }); }
            catch (SgqUnavailableException ex) { return StatusCode(503, new { message = ex.Message }); }
        }

        public sealed record AcessoSgqRequest(string SgqUserId, string Perfil, string? Empresa, int? LocalUserId = null);

        [HttpPost("/api/usuarios/acesso-sgq")]
        [Authorize(Roles = PerfisAcesso.UserAdm)]
        public async Task<IActionResult> ConcederAcessoSgq([FromBody] AcessoSgqRequest dados, CancellationToken ct)
        {
            if (_sgq?.Configured != true) return StatusCode(503, new { message = "Integração SGQ não configurada." });
            try
            {
                var user = await _sgq.GrantAsync(dados.SgqUserId, dados.Perfil, dados.Empresa, GetCurrentUserId(), ct, dados.LocalUserId);
                if (IsCurrentUser(user.Id))
                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                        UsuarioPrincipalFactory.Criar(user, User.FindFirstValue(UsuarioPrincipalFactory.SgqStampClaim)),
                        await PropriedadesSessaoAtual());
                return Json(new { success = true, message = "Vínculo e acesso local salvos. Nenhuma senha ou conta foi alterada no SGQ.", usuario_id = user.Id });
            }
            catch (SgqUnavailableException ex) { return StatusCode(503, new { message = ex.Message }); }
            catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
        }

        private async Task<AuthenticationProperties> PropriedadesSessaoAtual()
        {
            var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var properties = new AuthenticationProperties
            {
                IsPersistent = current.Properties?.IsPersistent ?? false,
                ExpiresUtc = current.Properties?.ExpiresUtc,
                AllowRefresh = UsuarioPrincipalFactory.UsaSgq(User) ? false : current.Properties?.AllowRefresh
            };
            return properties;
        }

        [HttpDelete("/api/usuarios/{id:int}")]
        [Authorize(Roles = PerfisAcesso.UserAdm)]
        public async Task<IActionResult> DeletarUsuario(int id)
        {
            if (!CanManageUser(id))
            {
                Response.StatusCode = 403;
                return Json(new { success = false, message = "Acesso negado" });
            }

            try
            {
                await _authService.DeletarUsuarioAsync(id);
                return Json(new { success = true, message = "Usuário deletado com sucesso" });
            }
            catch (System.Exception ex)
            {
                Response.StatusCode = 400;
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("/api/usuario-atual")]
        public async Task<IActionResult> UsuarioAtual()
        {
            if (!User.Identity?.IsAuthenticated ?? true)
            {
                Response.StatusCode = 401;
                return Json(new { success = false, message = "Não autenticado" });
            }

            var userId = GetCurrentUserId();
            if (!userId.HasValue)
            {
                Response.StatusCode = 401;
                return Json(new { success = false, message = "Não autenticado" });
            }

            try
            {
                var usuario = await _authService.BuscarPorIdAsync(userId.Value);
                return Json(new
                {
                    success = true,
                    usuario = new
                    {
                        id = usuario.Id,
                        name = usuario.Name,
                        login = usuario.Login,
                        email = usuario.Email,
                        perfil = PerfilVisivel(usuario),
                        empresa = usuario.Empresa
                    }
                });
            }
            catch (System.Exception ex)
            {
                Response.StatusCode = 404;
                return Json(new { success = false, message = ex.Message });
            }
        }

        private string PerfilVisivel(Usuario usuario) => IsCurrentUser(usuario.Id) && UsuarioPrincipalFactory.UsaSgq(User)
            ? PerfisAcesso.UserPadrao : usuario.Perfil;

        private int? GetCurrentUserId()
        {
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(idStr, out var id))
            {
                return id;
            }

            return null;
        }

        private bool IsCurrentUser(int id)
        {
            var currentId = GetCurrentUserId();
            return currentId.HasValue && currentId.Value == id;
        }

        private bool CanManageUser(int id)
        {
            return User.IsInRole(PerfisAcesso.UserAdm) || IsCurrentUser(id);
        }
    }
}
