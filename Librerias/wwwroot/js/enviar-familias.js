// Enviar a cada familia la hoja de su hijo/a (Pages/Shared/_EnviarModal.cshtml).
// Mail: lo manda el servidor con el PDF adjunto. WhatsApp: se abre el chat con el mensaje
// y el enlace ya escritos (WhatsApp no permite mandar mensajes solos desde una página web).
(function () {
    "use strict";
    const $id = id => document.getElementById(id);
    const e = s => App.escape(s == null ? "" : String(s));
    const LOTE = 5;

    let pedido = null;   // { id, alumnos, nenes, nombre }
    let datos = null;    // respuesta de api/pedidos/{id}/enlaces
    let sel = new Set(); // alumnos tildados para el mail
    let enviando = false;

    const claveEnvios = id => "envios:" + id;
    function leerEnvios() {
        try { return Object.assign({ mail: {}, wsp: {} }, JSON.parse(localStorage.getItem(claveEnvios(pedido.id)) || "{}")); }
        catch { return { mail: {}, wsp: {} }; }
    }
    function marcar(tipo, n) {
        const s = leerEnvios();
        s[tipo][n] = Date.now();
        try { localStorage.setItem(claveEnvios(pedido.id), JSON.stringify(s)); } catch { }
    }
    const fecha = t => new Date(t).toLocaleDateString("es-AR", { day: "2-digit", month: "2-digit" });

    function mensaje(a) {
        const donde = [datos.aula, datos.escuela].filter(Boolean).join(" · ");
        return `¡Hola, familia de ${a.nombre}! 👋\n` +
            `Les comparto la lista de útiles${donde ? " de " + donde : ""}.\n` +
            `La pueden ver y descargar acá:\n${a.url}\n\n` +
            `Saludos${datos.docente ? ",\n" + datos.docente : "."}`;
    }

    function render() {
        const cuerpo = $id("enviarCuerpo");
        const conNombre = datos.alumnos.filter(a => a.nombre);
        if (conNombre.length === 0) {
            $id("enviarPie").classList.add("d-none");
            cuerpo.innerHTML = `<div class="empty py-4">
                    <div class="ico"><i class="fa-solid fa-users"></i></div>
                    <h3>Esta lista no tiene los alumnos cargados</h3>
                    <p class="mb-3">Editá el pedido y, en <b>Alumnos</b>, subí la planilla o pegá la lista con el nombre, el mail y/o el WhatsApp de cada familia.</p>
                    <a class="btn btn-brand" href="${App.url("Listas/Create?id=" + pedido.id)}"><i class="fa-solid fa-user-plus mr-1"></i> Cargar alumnos</a>
                </div>`;
            return;
        }
        const envios = leerEnvios();
        const conMail = datos.alumnos.filter(a => a.email);
        const puedeMail = datos.mailConfigurado && conMail.length > 0;
        const sinContacto = datos.alumnos.filter(a => !a.email && !a.wa).length;

        cuerpo.innerHTML = `
            <div class="alert-x info mb-3"><i class="fa-solid fa-circle-info"></i><div>
                Cada familia recibe <b>solo la hoja de su hijo/a</b>, con su nombre y el dibujo elegido en la ventana del PDF.
                Por mail va el PDF adjunto; por WhatsApp, un enlace para verla y descargarla.
            </div></div>
            ${!datos.mailConfigurado && conMail.length ? `<div class="alert-x warn mb-3"><i class="fa-solid fa-triangle-exclamation"></i><div>
                El envío automático por mail todavía no está activado en el sistema. Mientras tanto podés usar WhatsApp o copiar el enlace de cada alumno.</div></div>` : ""}
            ${sinContacto ? `<div class="small text-muted mb-2"><i class="fa-regular fa-address-book mr-1"></i>${sinContacto} ${sinContacto === 1 ? "alumno no tiene" : "alumnos no tienen"} mail ni WhatsApp: podés copiar su enlace y mandarlo como quieras.</div>` : ""}
            ${puedeMail ? `<div class="d-flex align-items-center justify-content-between flex-wrap border-bottom pb-2 mb-1" style="gap:.5rem">
                <div class="custom-control custom-checkbox">
                    <input type="checkbox" class="custom-control-input" id="enviarTodos">
                    <label class="custom-control-label fw-600" for="enviarTodos">Marcar todos los que tienen mail (${conMail.length})</label>
                </div>
            </div>` : ""}
            <div id="enviarLista">${datos.alumnos.map(a => fila(a, envios, puedeMail)).join("")}</div>`;
        $id("enviarPie").classList.toggle("d-none", !puedeMail);
        actualizarBoton();
    }

    function fila(a, envios, puedeMail) {
        const nombre = a.nombre || `Alumno ${a.numero}`;
        const contacto = [a.email, a.whatsapp].filter(Boolean).map(e).join(" · ") || "Sin contacto";
        const mailOk = envios.mail[a.numero], wspOk = envios.wsp[a.numero];
        const estado = [mailOk ? `<span class="text-success"><i class="fa-solid fa-envelope-circle-check mr-1"></i>Mail ${fecha(mailOk)}</span>` : "",
                        wspOk ? `<span class="text-success"><i class="fa-brands fa-whatsapp mr-1"></i>${fecha(wspOk)}</span>` : ""].filter(Boolean).join("<br>");
        return `<div class="envio-fila" data-fila="${a.numero}">
            ${puedeMail ? `<div class="custom-control custom-checkbox mr-0">
                <input type="checkbox" class="custom-control-input" id="env${a.numero}" data-sel="${a.numero}" ${a.email ? "" : "disabled"} ${sel.has(a.numero) ? "checked" : ""}>
                <label class="custom-control-label" for="env${a.numero}"><span class="sr-only">Enviar mail a ${e(nombre)}</span></label></div>` : ""}
            <div class="quien"><b>${a.numero}. ${e(nombre)}</b><small>${contacto}${a.whatsapp && !a.wa ? ' <span class="text-danger">(WhatsApp no válido)</span>' : ""}</small></div>
            <div class="estado" data-estado="${a.numero}">${estado}</div>
            ${a.wa ? `<a class="btn btn-sm btn-wsp ${wspOk ? "enviado" : ""}" href="https://wa.me/${a.wa}?text=${encodeURIComponent(mensaje(Object.assign({}, a, { nombre })))}" target="_blank" rel="noopener" data-wsp="${a.numero}" title="Abrir WhatsApp con el mensaje listo"><i class="fa-brands fa-whatsapp"></i><span class="d-none d-sm-inline ml-1">WhatsApp</span></a>` : ""}
            <button type="button" class="btn btn-sm btn-light-x" data-copiar="${a.numero}" title="Copiar mensaje con el enlace"><i class="fa-regular fa-copy"></i></button>
            <a class="btn btn-sm btn-light-x" href="${e(a.url)}" target="_blank" rel="noopener" title="Ver la hoja"><i class="fa-regular fa-eye"></i></a>
        </div>`;
    }

    function actualizarBoton() {
        const b = $id("enviarMails");
        b.disabled = enviando || sel.size === 0;
        b.querySelector("span").textContent = sel.size ? `Enviar por mail (${sel.size})` : "Enviar por mail";
        const todos = $id("enviarTodos");
        if (todos) {
            const conMail = datos.alumnos.filter(a => a.email).length;
            todos.checked = sel.size > 0 && sel.size === conMail;
            todos.indeterminate = sel.size > 0 && sel.size < conMail;
        }
    }

    async function enviarMails() {
        const numeros = [...sel].sort((x, y) => x - y);
        if (!numeros.length) return;
        const ok = await App.confirm({
            title: `¿Enviar ${numeros.length} ${numeros.length === 1 ? "mail" : "mails"}?`, icon: "question",
            text: "Cada familia recibe su hoja en PDF. Si responden, la respuesta te llega a tu mail.", confirmText: "Sí, enviar"
        });
        if (!ok) return;
        enviando = true;
        actualizarBoton();
        const hojas = PdfFondos.hojas(pedido.id, pedido.alumnos, pedido.nenes);
        let bien = 0, mal = 0;
        for (let i = 0; i < numeros.length; i += LOTE) {
            const lote = numeros.slice(i, i + LOTE);
            $id("enviarProgreso").innerHTML = `<span class="spinner-border spinner-border-sm mr-1"></span>Enviando ${Math.min(i + lote.length, numeros.length)} de ${numeros.length}...`;
            lote.forEach(n => { const el = document.querySelector(`[data-estado="${n}"]`); if (el) el.innerHTML = '<span class="spinner-border spinner-border-sm text-muted"></span>'; });
            let res;
            try {
                res = (await App.api(`api/pedidos/${pedido.id}/enviarMails`, { method: "POST", body: { hojas, numeros: lote } })).resultados;
            } catch (ex) {
                res = lote.map(n => ({ numero: n, ok: false, error: ex.message }));
            }
            res.forEach(r => {
                const el = document.querySelector(`[data-estado="${r.numero}"]`);
                if (r.ok) {
                    bien++;
                    marcar("mail", r.numero);
                    sel.delete(r.numero);
                    const chk = document.querySelector(`[data-sel="${r.numero}"]`);
                    if (chk) chk.checked = false;
                    if (el) el.innerHTML = '<span class="text-success"><i class="fa-solid fa-envelope-circle-check mr-1"></i>Enviado</span>';
                } else {
                    mal++;
                    if (el) el.innerHTML = `<span class="text-danger" title="${e(r.error)}"><i class="fa-solid fa-circle-exclamation mr-1"></i>${e(r.error || "Error")}</span>`;
                }
            });
        }
        enviando = false;
        $id("enviarProgreso").textContent = "";
        actualizarBoton();
        if (mal === 0) App.toast(`Se ${bien === 1 ? "envió 1 mail" : "enviaron " + bien + " mails"}`);
        else App.error(`Se enviaron ${bien} y fallaron ${mal}. Revisá los marcados en rojo y probá de nuevo.`, "Algunos mails no se enviaron");
    }

    function conectar() {
        const modal = $id("modalEnviar");
        if (!modal || modal.dataset.listo) return;
        modal.dataset.listo = "1";
        if (window.Pedido) Pedido.modalConAtras("#modalEnviar");
        $id("enviarMails").addEventListener("click", enviarMails);
        modal.addEventListener("change", ev => {
            if (ev.target.id === "enviarTodos") {
                sel = ev.target.checked ? new Set(datos.alumnos.filter(a => a.email).map(a => a.numero)) : new Set();
                document.querySelectorAll("[data-sel]").forEach(c => c.checked = sel.has(+c.dataset.sel));
                actualizarBoton();
            } else if (ev.target.dataset.sel) {
                const n = +ev.target.dataset.sel;
                ev.target.checked ? sel.add(n) : sel.delete(n);
                actualizarBoton();
            }
        });
        modal.addEventListener("click", async ev => {
            const w = ev.target.closest("[data-wsp]");
            if (w) {
                marcar("wsp", +w.dataset.wsp);
                w.classList.add("enviado");
                const el = document.querySelector(`[data-estado="${w.dataset.wsp}"]`);
                if (el && !el.textContent.includes("/")) el.insertAdjacentHTML("beforeend", `<span class="text-success d-block"><i class="fa-brands fa-whatsapp mr-1"></i>${fecha(Date.now())}</span>`);
                return;
            }
            const c = ev.target.closest("[data-copiar]");
            if (c) {
                const a = datos.alumnos.find(x => x.numero === +c.dataset.copiar);
                const texto = a.nombre ? mensaje(a) : a.url;
                try { await navigator.clipboard.writeText(texto); App.toast("Mensaje con el enlace copiado"); }
                catch { Swal.fire({ title: "Copiá el mensaje", input: "textarea", inputValue: texto, confirmButtonText: "Listo" }); }
            }
        });
    }

    window.EnviarFamilias = {
        /** opts: { id, alumnos, nenes, nombre } */
        async abrir(opts) {
            conectar();
            pedido = { id: +opts.id, alumnos: +opts.alumnos, nenes: opts.nenes === "" || opts.nenes == null ? null : +opts.nenes, nombre: opts.nombre || "" };
            $id("enviarSub").textContent = pedido.nombre;
            $id("enviarPie").classList.add("d-none");
            $id("enviarCuerpo").innerHTML = '<div class="skeleton mb-2" style="height:60px"></div><div class="skeleton mb-2" style="height:44px"></div><div class="skeleton mb-2" style="height:44px"></div>';
            $("#modalEnviar").modal("show");
            try {
                const hojas = PdfFondos.hojas(pedido.id, pedido.alumnos, pedido.nenes);
                datos = await App.api(`api/pedidos/${pedido.id}/enlaces`, { method: "POST", body: { hojas } });
                // Se tildan los que tienen mail y todavía no se les mandó.
                const envios = leerEnvios();
                sel = new Set(datos.mailConfigurado ? datos.alumnos.filter(a => a.email && !envios.mail[a.numero]).map(a => a.numero) : []);
                render();
            } catch (ex) {
                $id("enviarCuerpo").innerHTML = `<div class="alert-x danger"><i class="fa-solid fa-circle-exclamation"></i><div>No se pudieron preparar los envíos: ${e(ex.message)}</div></div>`;
            }
        }
    };
})();
