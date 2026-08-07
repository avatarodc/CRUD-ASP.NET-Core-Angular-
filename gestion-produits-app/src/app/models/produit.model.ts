export interface Produit {
  id: number;
  nom: string;
  description: string;
  prix: number;
  quantite: number;
  imageUrl?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateProduitDto {
  nom: string;
  description: string;
  prix: number;
  quantite: number;
}

export interface UpdateProduitDto {
  nom: string;
  description: string;
  prix: number;
  quantite: number;
}
