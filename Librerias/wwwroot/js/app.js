// Utilidades comunes de la interfaz
(function () {
    "use strict";

    const fmtMoney = new Intl.NumberFormat("es-AR", { style: "currency", currency: "ARS", minimumFractionDigits: 2 });
    const fmtNum = new Intl.NumberFormat("es-AR");

    const App = {
        base: document.documentElement.getAttribute("data-base") || "/",

        url(path) { return this.base.replace(/\/$/, "") + "/" + String(path).replace(/^\//, ""); },

        money(n) { return fmtMoney.format(Number(n) || 0); },
        num(n) { return fmtNum.format(Number(n) || 0); },

        escape(s) {
            return String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
        },

        normalize(s) {
            return String(s ?? "").toLowerCase().normalize("NFD").replace(/[̀-ͯ]/g, "");
        },

        toast(msg, icon = "success") {
            if (!window.Swal) { alert(msg); return; }
            Swal.fire({ toast: true, position: "top-end", icon, title: msg, showConfirmButton: false, timer: 2600, timerProgressBar: true });
        },

        async confirm({ title = "¿Estás seguro?", text = "", html = null, confirmText = "Sí, continuar", danger = false, icon = "warning" } = {}) {
            if (!window.Swal) return window.confirm(title + "\n" + text);
            const r = await Swal.fire({
                title, icon,
                text: html ? undefined : text,
                html: html || undefined,
                showCancelButton: true,
                confirmButtonText: confirmText,
                cancelButtonText: "Cancelar",
                reverseButtons: true,
                focusCancel: danger,
                confirmButtonColor: danger ? "#dc2626" : undefined
            });
            return r.isConfirmed;
        },

        error(msg, title = "No se pudo completar") {
            if (!window.Swal) { alert(msg); return; }
            Swal.fire({ icon: "error", title, html: App.escape(msg).split("\n").join("<br>"), confirmButtonText: "Entendido" });
        },

        async api(path, options = {}) {
            const opts = Object.assign({ headers: {} }, options);
            if (opts.body && typeof opts.body !== "string" && !(opts.body instanceof FormData)) {
                opts.body = JSON.stringify(opts.body);
                opts.headers["Content-Type"] = "application/json";
            }
            const res = await fetch(this.url(path), opts);
            let data = null;
            const text = await res.text();
            try { data = text ? JSON.parse(text) : null; } catch { data = text; }
            if (!res.ok) {
                const msg = (data && (data.message || data.title)) || (typeof data === "string" && data) || "Error " + res.status;
                throw new Error(msg);
            }
            return data;
        },

        descargar(url) {
            const a = document.createElement("a");
            a.href = url;
            a.download = "";
            document.body.appendChild(a);
            a.click();
            a.remove();
        },

        imgFallback(img) {
            img.onerror = null;
            img.src = App.url("image/producto-sin-imagen.jpg");
        }
    };
    window.App = App;

    // ----- Sidebar móvil -----
    const sidebar = document.getElementById("sidebar");
    const backdrop = document.getElementById("sidebarBackdrop");
    function toggleSidebar(open) {
        if (!sidebar) return;
        sidebar.classList.toggle("open", open);
        backdrop && backdrop.classList.toggle("show", open);
        document.body.style.overflow = open ? "hidden" : "";
    }
    document.querySelectorAll("[data-toggle-sidebar]").forEach(b => b.addEventListener("click", () => toggleSidebar(!sidebar.classList.contains("open"))));
    backdrop && backdrop.addEventListener("click", () => toggleSidebar(false));
    window.addEventListener("resize", () => { if (window.innerWidth >= 992) toggleSidebar(false); });

    // ----- Mostrar / ocultar clave -----
    document.addEventListener("click", e => {
        const btn = e.target.closest(".toggle-pass");
        if (!btn) return;
        const input = btn.parentElement.querySelector("input");
        const show = input.type === "password";
        input.type = show ? "text" : "password";
        btn.innerHTML = show ? '<i class="fa-regular fa-eye-slash"></i>' : '<i class="fa-regular fa-eye"></i>';
    });

    // ----- Imagenes rotas -----
    document.addEventListener("error", e => {
        const el = e.target;
        if (el.tagName === "IMG" && el.hasAttribute("data-fallback")) App.imgFallback(el);
    }, true);

    // ----- Confirmación genérica para formularios de borrado -----
    document.addEventListener("submit", async e => {
        const form = e.target;
        if (!form.matches("[data-confirm]") || form.dataset.confirmed) return;
        e.preventDefault();
        const ok = await App.confirm({
            title: form.dataset.confirm,
            text: form.dataset.confirmText || "",
            confirmText: form.dataset.confirmButton || "Sí, eliminar",
            danger: true
        });
        if (ok) { form.dataset.confirmed = "1"; form.submit(); }
    });

    // ----- Botones con estado "guardando" -----
    document.addEventListener("submit", e => {
        const form = e.target;
        if (form.matches("[data-confirm]") && !form.dataset.confirmed) return;
        if (window.jQuery && jQuery(form).data("validator") && !jQuery(form).valid()) return;
        const btn = form.querySelector("[data-loading]");
        if (btn) {
            btn.disabled = true;
            btn.innerHTML = '<span class="spinner-border spinner-border-sm mr-2" style="color:#fff"></span>' + btn.dataset.loading;
        }
    });

    // ----- Cambio de clave (modal del menú de usuario) -----
    const formClave = document.getElementById("formCambiarClave");
    if (formClave) {
        formClave.addEventListener("submit", async e => {
            e.preventDefault();
            const actual = formClave.querySelector("[name=actual]").value;
            const nueva = formClave.querySelector("[name=nueva]").value;
            const repetir = formClave.querySelector("[name=repetir]").value;
            const err = formClave.querySelector(".form-error");
            err.classList.add("d-none");
            const fail = m => { err.textContent = m; err.classList.remove("d-none"); };
            if (nueva.length < 6) return fail("La nueva clave debe tener al menos 6 caracteres.");
            if (nueva !== repetir) return fail("Las claves nuevas no coinciden.");
            const btn = formClave.querySelector("button[type=submit]");
            btn.disabled = true;
            try {
                await App.api("api/usuarios/cambiarClave", { method: "POST", body: { actual, nueva } });
                $("#modalClave").modal("hide");
                formClave.reset();
                App.toast("Tu clave se cambió correctamente");
            } catch (ex) {
                fail(ex.message);
            } finally {
                btn.disabled = false;
            }
        });
    }

    // ----- Mensajes enviados desde el servidor (TempData) -----
    const flash = document.getElementById("flash-data");
    if (flash && flash.dataset.msg) {
        window.addEventListener("load", () => App.toast(flash.dataset.msg, flash.dataset.type || "success"));
    }
})();
