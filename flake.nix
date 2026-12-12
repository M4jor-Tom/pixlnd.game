{
  description = "pixlnd — Cube World rebuild toolchain";

  # unstable: 4.7.2 (D2 verified 2026-08-18); the stable channel still ships 4.7.1
  inputs.nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";
  inputs.csharp-nixpkgs.url = "github:NixOS/nixpkgs/4e56bf3b11af537affd20d3dc0562e236df75b39";
  inputs.nixgl = {
    # nix-community/nixGL#221: current nixpkgs, open-module detection and Vulkan ICD names.
    url = "github:KeeTraxx/nixGL/51471fb4760efda2defba73bc1c264b7ba5364c2";
    flake = false; # Imported with our nixpkgs below, without nixGL's separate toolchain.
  };

  inputs.linkml-gdscript.url = "github:M4jor-Tom/linkml-gdscript";

  outputs = { self, nixpkgs, csharp-nixpkgs, nixgl, linkml-gdscript }:
    let
      forAll = f: nixpkgs.lib.genAttrs [ "x86_64-linux" "aarch64-linux" "x86_64-darwin" "aarch64-darwin" ]
        (system: f system nixpkgs.legacyPackages.${system});
    in {
      apps = nixpkgs.lib.genAttrs [ "x86_64-linux" ] (system:
        let
          pkgs = csharp-nixpkgs.legacyPackages.${system};
          engine = pkgs.godot-mono.unwrapped;
          launcher = pkgs.writeShellScript "pixlnd" ''
            export PATH="${pkgs.lib.makeBinPath [ pkgs.dotnet-sdk_8 engine pkgs.python3 pkgs.systemd pkgs.coreutils ]}:$PATH"
            export PIXLND_ROOT="''${PIXLND_ROOT:-$PWD}"
            exec ${pkgs.bash}/bin/bash "$PIXLND_ROOT/scripts/play_csharp.sh" "$@"
          '';
        in {
          default = { type = "app"; program = toString launcher; };
        } // pkgs.lib.optionalAttrs (system == "x86_64-linux") {
          nvidia = let
            drivers = (import nixgl {
              pkgs = import csharp-nixpkgs { inherit system; config.allowUnfree = true; };
              enable32bits = false;
            }).auto.nixVulkanNvidia;
          in {
            type = "app";
            program = toString (pkgs.writeShellScript "pixlnd-nvidia" ''
              exec ${drivers}/bin/${drivers.name} ${launcher} "$@"
            '');
          };
        });
      devShells = forAll (system: pkgs:
        let
          # LinkML's native wheel needs libstdc++ on Linux. Scope it to Python,
          # including uv-created venvs; never alter Godot's library environment.
          schemaPython = (pkgs.python312.withPackages (_: [])).override {
            makeWrapperArgs = pkgs.lib.optionals pkgs.stdenv.hostPlatform.isLinux [
              "--prefix" "LD_LIBRARY_PATH" ":" "${pkgs.stdenv.cc.cc.lib}/lib"
            ];
          };
        in {
        default = let
          cpkgs = csharp-nixpkgs.legacyPackages.${system};
          python = (cpkgs.python312.withPackages (_: [])).override {
            makeWrapperArgs = cpkgs.lib.optionals cpkgs.stdenv.hostPlatform.isLinux [
              "--prefix" "LD_LIBRARY_PATH" ":" "${cpkgs.stdenv.cc.cc.lib}/lib"
            ];
          };
        in cpkgs.mkShell {
          UV_PYTHON = "${python}/bin/python3.12";
          PIXLND_SCHEMA_LIBRARY_PATH = "${cpkgs.stdenv.cc.cc.lib}/lib";
          UV_PYTHON_DOWNLOADS = "never";
          shellHook = ''export NUGET_PACKAGES="$PWD/tools/csharp/.nuget/packages"'';
          packages = with cpkgs; [ dotnet-sdk_8 godot-mono.unwrapped uv python3
            pre-commit ruff shfmt jq bash systemd coreutils xvfb-run git ];
        };
        legacy = pkgs.mkShell {
          # Development-only analyzer; not an input to either shipped launcher.
          GDMETRICS_G4 = pkgs.fetchFromGitHub {
            owner = "JaponBaligi";
            repo = "gdmetrics-g4";
            rev = "52e7b62ac5fa3dad032c3d91cf629654a6441133"; # v1.6.1
            hash = "sha256-IDERnxQumeO0egIb0oKu67rR8HhzxqjTMhPXGxj8VYc=";
          };
          # Standalone schema tooling; never download an alternate interpreter.
          # Reached only through uv: on PATH it would shadow gdtoolkit's python3.
          UV_PYTHON = "${schemaPython}/bin/python3.12";
          UV_PYTHON_DOWNLOADS = "never";
          packages = with pkgs; [
            godot_4   # engine + headless validator: godot --headless -s ontology/validate.gd
            nodejs    # ontology edit/cross-ref scripts
            uv        # hash-locked schema dependencies
            (writeShellScriptBin "regenerate-domain" ''
              # The generator needs a newer uv build backend than the game's pinned uv.
              exec ${linkml-gdscript.inputs.nixpkgs.legacyPackages.${system}.uv}/bin/uv run \
                --project ${linkml-gdscript} --locked --isolated --no-dev --no-editable \
                gen-gdscript ontology/schema/pixlnd.yaml -d game/generated/domain "$@"
            '')
            gdb       # native debugger (development tool only)
            pre-commit # shared pre-push / CI gate
            gdtoolkit_4 # GDScript formatting + lint
            jq        # JSON sanity checks on ontology/instances
            shfmt     # parser for Python/Bash limits (scripts/check_python_bash.py)
            ruff      # Python lint + format check (ruff.toml); PyPI's binary cannot run on NixOS
            bash      # test loops: `nix develop -c bash -c ...` (zsh does not word-split $var, see HANDOFF gotchas)
          ];
          # ponytail: no export templates here; CI downloads its own (.github/workflows/release.yml).
          # Add godot_4-export-templates-bin only if a local --export-release is ever wanted.
        };
      });
    };
}
