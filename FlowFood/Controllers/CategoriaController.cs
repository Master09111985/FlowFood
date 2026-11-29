using FlowFood.Models;
using FlowFood.Models.Dtos;
using FlowFood.Repositorio.IRepositorio;
using Microsoft.AspNetCore.Mvc;

namespace FlowFood.Controllers
{
    [Route("flowfood/[controller]")]
    [ApiController]
    public class CategoriaController : ControllerBase
    {
        private readonly ICategoriaRepositorio _caRepo;

        public CategoriaController(ICategoriaRepositorio caRepo)
        {
            _caRepo = caRepo;
        }

        [HttpGet("listarcategorias")]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCategorias()
        {
            var listaCategorias = await _caRepo.GetCategoriasAsync();
            var listaCategoriasDto = listaCategorias.Select(c => new CategoriaDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Descripcion = c.Descripcion,
                Estado = c.Estado
            }).ToList();

            return Ok(listaCategoriasDto);
        }

        [HttpGet("listarcategoriasactivas")]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCategoriasActivasAsync()
        {
            var listaCategorias = await _caRepo.GetCategoriasAsync();
            var listaCategoriasDto = listaCategorias
              .Where(c => c.Estado)
              .Select(c => new CategoriaDto
              {
                  Id = c.Id,
                  Nombre = c.Nombre,
                  Descripcion = c.Descripcion,
                  Estado = c.Estado
              }).ToList();

            return Ok(listaCategoriasDto);
        }

        [HttpGet("{categoriaId:int}", Name = "GetCategoria")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetCategoria(int categoriaId)
        {
            var categoria = await _caRepo.GetCategoriaAsync(categoriaId);
            if (categoria == null)
                return NotFound();

            var dto = new CategoriaDto
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion,
                Estado = categoria.Estado
            };

            return Ok(dto);
        }

        [HttpPost("crearcategoria")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> CrearCategoria([FromBody] CrearCategoriaDto crearCategoriaDto)
        {
            if (!ModelState.IsValid || crearCategoriaDto == null)
                return BadRequest(ModelState);

            var nombreLimpio = crearCategoriaDto.Nombre.Trim();
            if (await _caRepo.ExisteCategoriaXNombreAsync(nombreLimpio))
            {
                ModelState.AddModelError("", "La categoría ya existe.");
                return Conflict(ModelState);
            }

            var categoria = new Categoria
            {
                Nombre = nombreLimpio,
                Descripcion = crearCategoriaDto.Descripcion,
                Estado = crearCategoriaDto.Estado
            };

            if (!await _caRepo.CrearCategoriaAsync(categoria))
            {
                ModelState.AddModelError("", $"Algo salió mal guardando el registro: {categoria.Nombre}");
                return StatusCode(500, ModelState);
            }

            var dtoCreado = new CategoriaDto
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion,
                Estado = categoria.Estado
            };

            return CreatedAtRoute("GetCategoria", new { categoriaId = categoria.Id }, dtoCreado);
        }

        [HttpPatch("{categoriaId:int}", Name = "ActualizarPatchCategoria")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> ActualizarPatchCategoria(int categoriaId, [FromBody] CategoriaDto categoriaDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (categoriaDto == null || categoriaId != categoriaDto.Id)
                return BadRequest(ModelState);

            if (!await _caRepo.ExisteCategoriaAsync(categoriaId))
                return NotFound();

            var categoria = new Categoria
            {
                Id = categoriaId,
                Nombre = categoriaDto.Nombre.Trim(),
                Descripcion = categoriaDto.Descripcion,
                Estado = categoriaDto.Estado
            };

            if (!await _caRepo.ActualizarCategoriaAsync(categoria))
            {
                ModelState.AddModelError("", $"Algo salió mal actualizando el registro: {categoria.Nombre}");
                return StatusCode(500, ModelState);
            }

            return NoContent();
        }

        [HttpDelete("{categoriaId:int}", Name = "BorrarCategoria")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> BorrarCategoria(int categoriaId)
        {
            if (!await _caRepo.ExisteCategoriaAsync(categoriaId))
                return NotFound();

            var categoria = await _caRepo.GetCategoriaAsync(categoriaId);

            try
            {
                if (!await _caRepo.BorrarCategoriaAsync(categoria))
                {
                    ModelState.AddModelError("", $"Algo salió mal borrando el registro: {categoria.Nombre}");
                    return StatusCode(500, ModelState);
                }
            }
            catch (Exception)
            {
                ModelState.AddModelError("", $"No se puede eliminar '{categoria.Nombre}' porque tiene platillos asociados.");
                return BadRequest(ModelState);
            }

            return NoContent();
        }
    }
}